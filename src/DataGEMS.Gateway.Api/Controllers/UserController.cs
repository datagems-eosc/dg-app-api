using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Censor;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using Cite.WebTools.Validation;
using DataGEMS.Gateway.Api.Model;
using DataGEMS.Gateway.Api.Model.Lookup;
using DataGEMS.Gateway.Api.OpenApi;
using DataGEMS.Gateway.Api.Validation;
using DataGEMS.Gateway.App.Accounting;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.Censor;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.Model.Builder;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.UserProfiler;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Swashbuckle.AspNetCore.Annotations;
using DataGEMS.Gateway.Api.Exception;

namespace DataGEMS.Gateway.Api.Controllers
{
	[Route("api/user")]
	public class UserController : ControllerBase
	{
		private readonly CensorFactory _censorFactory;
		private readonly QueryFactory _queryFactory;
		private readonly BuilderFactory _builderFactory;
		private readonly ILogger<UserController> _logger;
		private readonly IAccountingService _accountingService;
		private readonly ErrorThesaurus _errors;
		private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;
		private readonly IAuthorizationContentResolver _authorizationContentResolver;
		private readonly IUserProfilerService _userProfilerService;

		public UserController(
			CensorFactory censorFactory,
			QueryFactory queryFactory,
			BuilderFactory builderFactory,
			ILogger<UserController> logger,
			IAccountingService accountingService,
			IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
			ErrorThesaurus errors,
			IAuthorizationContentResolver authorizationContentResolver,
			IUserProfilerService userProfilerService)
		{
			this._censorFactory = censorFactory;
			this._queryFactory = queryFactory;
			this._builderFactory = builderFactory;
			this._logger = logger;
			this._accountingService = accountingService;
			this._localizer = localizer;
			this._errors = errors;
			this._authorizationContentResolver = authorizationContentResolver;
			this._userProfilerService = userProfilerService;
		}

		[HttpPost("query")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(UserLookup.QueryValidator), "lookup")]
		[SwaggerOperation(Summary = "Query users")]
		[SwaggerResponse(statusCode: 200, description: "The list of matching users along with the count", type: typeof(QueryResult<App.Model.User>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<QueryResult<App.Model.User>> Query(
			[FromBody]
			[SwaggerRequestBody(description: "The query predicates", Required = true)]
			UserLookup lookup)
		{
			this._logger.Debug(new MapLogEntry("querying").And("type", nameof(App.Model.User)).And("lookup", lookup));

			IFieldSet censoredFields = await this._censorFactory.Censor<UserCensor>().Censor(lookup.Project, CensorContext.AsCensor());
			if (lookup.Project.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			UserQuery query = lookup.Enrich(this._queryFactory).DisableTracking().Authorize(AuthorizationFlags.Any);
			List<App.Data.User> datas = await query.CollectAsync(censoredFields);
			List<App.Model.User> models = await this._builderFactory.Builder<UserBuilder>().Authorize(AuthorizationFlags.Any).Build(censoredFields, datas);
			int count = (lookup.Metadata != null && lookup.Metadata.CountAll) ? await query.CountAsync() : models.Count;

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.User.AsAccountable());

			return new QueryResult<App.Model.User>(models, count);
		}

		[HttpGet("{id}")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Lookup user by id")]
		[SwaggerResponse(statusCode: 200, description: "The matching user", type: typeof(App.Model.User))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "Could not locate item with the provided id", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.User> Get(
			[FromRoute]
			[SwaggerParameter(description: "The id of the item to lookup", Required = true)]
			Guid id,
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.User)).And("id", id).And("fields", fieldSet));

			IFieldSet censoredFields = await this._censorFactory.Censor<UserCensor>().Censor(fieldSet, CensorContext.AsCensor(), id);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			UserQuery query = this._queryFactory.Query<UserQuery>().Ids(id).DisableTracking().Authorize(AuthorizationFlags.Any);
			App.Data.User data = await query.FirstAsync(censoredFields);
			App.Model.User model = await this._builderFactory.Builder<UserBuilder>().Authorize(AuthorizationFlags.Any).Build(censoredFields, data);
			if (model == null) throw new DGNotFoundException(this._localizer["general_notFound", id, nameof(App.Model.User)]);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.User.AsAccountable());

			return model;
		}

		[HttpPost("group/query")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(UserGroupLookup.QueryValidator), "lookup")]
		[SwaggerOperation(Summary = "Query user groups")]
		[SwaggerResponse(statusCode: 200, description: "The list of matching user groups along with the count", type: typeof(QueryResult<App.Model.UserGroup>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<QueryResult<App.Model.UserGroup>> Query(
			[FromBody]
			[SwaggerRequestBody(description: "The query predicates", Required = true)]
			UserGroupLookup lookup)
		{
			this._logger.Debug(new MapLogEntry("querying").And("type", nameof(App.Model.UserGroup)).And("lookup", lookup));

			IFieldSet censoredFields = await this._censorFactory.Censor<UserGroupCensor>().Censor(lookup.Project, CensorContext.AsCensor());
			if (lookup.Project.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			UserGroupHttpQuery query = lookup.Enrich(this._queryFactory).Authorize(AuthorizationFlags.Any);
			List<App.Service.AAI.Model.Group> datas = await query.CollectAsync();
			List<App.Model.UserGroup> models = await this._builderFactory.Builder<UserGroupBuilder>().Authorize(AuthorizationFlags.Any).Build(censoredFields, datas);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.UserGroup.AsAccountable());

			return new QueryResult<App.Model.UserGroup>(models, datas.Count);
		}

		[HttpGet("profile/me")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the profile of the logged in user")]
		[SwaggerResponse(statusCode: 200, description: "The profile of the logged in user. orcid.name is never returned here; it is only returned by the ORCID summary endpoint", type: typeof(App.Model.UserProfile))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "No fields were requested", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.UserProfile> ProfileMe(
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.UserProfile)).And("subject", "me").And("fields", fieldSet));

			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGApplicationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			IFieldSet censoredFields = await this._censorFactory.Censor<UserProfileCensor>().Censor(fieldSet, CensorContext.AsCensor(), userId);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			App.Model.UserProfile model = await this._userProfilerService.GetMeAsync(censoredFields);
			if (model == null)
				throw new DGNotFoundException(this._localizer["general_notFoundDueToEmptyFieldset", nameof(App.Model.UserProfile)]);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.UserProfile.AsAccountable());

			return model;
		}

		[HttpGet("profile/me/keywords")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the keywords of the logged in user's profile")]
		[SwaggerResponse(statusCode: 200, description: "The keywords of the logged in user's profile. status is ok when keywords are available; otherwise it says why there are none: pending, no_queries, no_keywords, error or no_profile", type: typeof(App.Model.UserProfileKeywords))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "No fields were requested", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.UserProfileKeywords> ProfileKeywordsMe(
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.UserProfileKeywords)).And("subject", "me").And("fields", fieldSet));

			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGApplicationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			IFieldSet censoredFields = await this._censorFactory.Censor<UserProfileKeywordsCensor>().Censor(fieldSet, CensorContext.AsCensor(), userId);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			App.Model.UserProfileKeywords model = await this._userProfilerService.GetMyKeywordsAsync(censoredFields);
			if (model == null)
				throw new DGNotFoundException(this._localizer["general_notFoundDueToEmptyFieldset", nameof(App.Model.UserProfileKeywords)]);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.UserProfile.AsAccountable());

			return model;
		}

		[HttpPost("profile/me/persist")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(App.Model.UserProfilePersist.PersistValidator), "model")]
		[SwaggerOperation(Summary = "Update the profile of the logged in user")]
		[SwaggerResponse(statusCode: 200, description: "The updated profile of the logged in user. orcid.name is never returned here; it is only returned by the ORCID summary endpoint", type: typeof(App.Model.UserProfile))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.UserProfile> PersistProfileMe(
			[FromBody]
			[SwaggerRequestBody(description: "The model to persist. All fields must be sent every time. Affiliation is required and cannot be empty. A missing or null dateOfBirth or location clears the stored value. If location is set, both city and country are required.", Required = true)]
			App.Model.UserProfilePersist model,
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("persisting").And("type", nameof(App.Model.UserProfilePersist)).And("subject", "me").And("fields", fieldSet));

			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGApplicationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			IFieldSet censoredFields = await this._censorFactory.Censor<UserProfileCensor>().Censor(fieldSet, CensorContext.AsCensor(), userId);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			App.Model.UserProfile persisted = await this._userProfilerService.UpdateMeAsync(model, censoredFields);

			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.UserProfile.AsAccountable());

			return persisted;
		}

		[HttpPost("profile/me/orcid/persist")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(App.Model.UserProfileOrcidPersist.PersistValidator), "model")]
		[SwaggerOperation(Summary = "Link an ORCID iD to the profile of the logged in user")]
		[SwaggerResponse(statusCode: 200, description: "The updated profile of the logged in user. orcid.name is never returned here; it is only returned by the ORCID summary endpoint", type: typeof(App.Model.UserProfile))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.UserProfile> LinkOrcidMe(
			[FromBody]
			[SwaggerRequestBody(description: "The ORCID iD to link. The id is required.", Required = true)]
			App.Model.UserProfileOrcidPersist model,
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("persisting").And("type", nameof(App.Model.UserProfileOrcidPersist)).And("subject", "me").And("fields", fieldSet));

			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGApplicationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			IFieldSet censoredFields = await this._censorFactory.Censor<UserProfileCensor>().Censor(fieldSet, CensorContext.AsCensor(), userId);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			App.Model.UserProfile persisted = await this._userProfilerService.LinkOrcidAsync(model, censoredFields);

			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.UserProfile.AsAccountable());

			return persisted;
		}

		[HttpDelete("profile/me/orcid")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Unlink the ORCID iD from the profile of the logged in user")]
		[SwaggerResponse(statusCode: 200, description: "The ORCID iD was unlinked")]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		public async Task UnlinkOrcidMe()
		{
			this._logger.Debug(new MapLogEntry("delete").And("type", nameof(App.Model.Orcid)).And("subject", "me"));

			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGApplicationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			await this._userProfilerService.UnlinkOrcidAsync();

			this._accountingService.AccountFor(KnownActions.Delete, KnownResources.UserProfile.AsAccountable());
		}

		[HttpGet("profile/orcid/{id}/summary")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the summary of an ORCID record")]
		[SwaggerResponse(statusCode: 200, description: "The ORCID record summary", type: typeof(App.Model.Orcid))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "No fields were requested", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: user-profiler, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.Orcid> GetOrcidSummary(
			[FromRoute]
			[SwaggerParameter(description: "The ORCID iD to look up", Required = true)]
			String id,
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.Orcid)).And("id", id).And("fields", fieldSet));

			IFieldSet censoredFields = await this._censorFactory.Censor<OrcidCensor>().Censor(fieldSet, CensorContext.AsCensor());
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			App.Model.Orcid model = await this._userProfilerService.GetOrcidSummaryAsync(id, censoredFields);
			if (model == null)
				throw new DGNotFoundException(this._localizer["general_notFoundDueToEmptyFieldset", nameof(App.Model.Orcid)]);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.Orcid.AsAccountable());

			return model;
		}
	}
}
