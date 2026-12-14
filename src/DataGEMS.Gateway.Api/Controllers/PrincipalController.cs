using Cite.Tools.Common.Extensions;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using Cite.WebTools.CurrentPrincipal;
using Cite.WebTools.Validation;
using DataGEMS.Gateway.Api.Model;
using DataGEMS.Gateway.Api.Model.Lookup;
using DataGEMS.Gateway.Api.OpenApi;
using DataGEMS.Gateway.Api.Transaction;
using DataGEMS.Gateway.Api.Validation;
using DataGEMS.Gateway.App.Accounting;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.Common.Auth;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Event;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.AAI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Swashbuckle.AspNetCore.Annotations;
using System.Security.Claims;
using DataGEMS.Gateway.Api.Exception;

namespace DataGEMS.Gateway.Api.Controllers
{
	[Route("api/principal")]
	public class PrincipalController : ControllerBase
	{
		private readonly ICurrentPrincipalResolverService _currentPrincipalResolverService;
		private readonly ILogger<PrincipalController> _logger;
		private readonly AccountBuilder _accountBuilder;
		private readonly IAAIService _aaiService;
		private readonly IAuthorizationContentResolver _authorizationContentResolver;
		private readonly App.Authorization.IAuthorizationService _authorizationService;
		private readonly ErrorThesaurus _errors;
		private readonly IAccountingService _accountingService;
		private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;
		private readonly EventBroker _eventBroker;
		private readonly QueryFactory _queryFactory;

		public PrincipalController(
			ILogger<PrincipalController> logger,
			ICurrentPrincipalResolverService currentPrincipalResolverService,
			IAuthorizationContentResolver authorizationContentResolver,
			App.Authorization.IAuthorizationService authorizationService,
			IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
			IAccountingService accountingService,
			QueryFactory queryFactory,
			IAAIService aaiService,
			ErrorThesaurus errors,
			EventBroker eventBroker,
			AccountBuilder accountBuilder)
		{
			this._logger = logger;
			this._currentPrincipalResolverService = currentPrincipalResolverService;
			this._authorizationContentResolver = authorizationContentResolver;
			this._authorizationService = authorizationService;
			this._accountingService = accountingService;
			this._accountBuilder = accountBuilder;
			this._queryFactory = queryFactory;
			this._aaiService = aaiService;
			this._errors = errors;
			this._localizer = localizer;
			this._eventBroker = eventBroker;
		}

		[HttpGet("me")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve information for the logged in user")]
		[SwaggerResponse(statusCode: 200, description: "The information available for the logged in user", type: typeof(Account))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Account> Me(
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = false)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("me").And("fields", fieldSet));
			if (fieldSet == null || fieldSet.IsEmpty()) fieldSet = new FieldSet(
				nameof(Account.UserId),
				nameof(Account.IsAuthenticated),
				nameof(Account.Roles),
				nameof(Account.Permissions),
				nameof(Account.DeferredPermissions),
				nameof(Account.More),
				new String[] { nameof(Account.Principal), nameof(Account.PrincipalInfo.Subject) }.AsIndexer(),
				new String[] { nameof(Account.Principal), nameof(Account.PrincipalInfo.Name) }.AsIndexer(),
				new String[] { nameof(Account.Principal), nameof(Account.PrincipalInfo.Username) }.AsIndexer(),
				new String[] { nameof(Account.Principal), nameof(Account.PrincipalInfo.GivenName) }.AsIndexer(),
				new String[] { nameof(Account.Principal), nameof(Account.PrincipalInfo.FamilyName) }.AsIndexer(),
				new String[] { nameof(Account.Principal), nameof(Account.PrincipalInfo.Email) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.Client) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.Issuer) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.TokenType) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.AuthorizedParty) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.Audience) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.ExpiresAt) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.IssuedAt) }.AsIndexer(),
				new String[] { nameof(Account.Token), nameof(Account.TokenInfo.Scope) }.AsIndexer());

			ClaimsPrincipal principal = this._currentPrincipalResolverService.CurrentPrincipal();

			Account me = await this._accountBuilder.Build(fieldSet, principal);

			return me;
		}

		[HttpPost("context-grants/query")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(ContextGrantLookup.QueryValidator), "lookup")]
		[SwaggerOperation(Summary = "Query context grants")]
		[SwaggerResponse(statusCode: 200, description: "The list of matching context grants", type: typeof(App.Common.Auth.ContextGrant))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<List<App.Common.Auth.ContextGrant>> Query(
			[FromBody]
			[SwaggerRequestBody(description: "The query predicates", Required = true)]
			ContextGrantLookup lookup)
		{
			this._logger.Debug(new MapLogEntry("querying").And("type", nameof(App.Common.Auth.ContextGrant)).And("lookup", lookup));

			ContextGrantQuery query = lookup.Enrich(this._queryFactory);
			List<App.Common.Auth.ContextGrant> datas = await query.CollectAsync();

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return datas;
		}

		[HttpGet("me/context-grants")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the logged in user")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the logged in user", type: typeof(List<App.Common.Auth.ContextGrant>))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<List<App.Common.Auth.ContextGrant>> ContextGrantsMe()
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("subject", "me"));

			String subjectId = await this._authorizationContentResolver.SubjectIdOfCurrentUser();
			List<App.Common.Auth.ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectId);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("me/context-grants/collection")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the logged in user relevant to the provided collections")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the logged in user for the provided collection", type: typeof(Dictionary<String, HashSet<String>>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Dictionary<Guid, HashSet<String>>> ContextGrantsCollectionMe(
			[FromQuery]
			[SwaggerParameter(description: "The collection id to retrieve context grants for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("subject", "me").And("target", "collection").And("id", id));

			if (id == null || id.Length == 0) return new Dictionary<Guid, HashSet<string>>();
			Dictionary<Guid, HashSet<String>> grants = await this._authorizationContentResolver.ContextRolesForCollectionOfUser(id);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("me/context-grants/dataset")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the logged in user relevant to the provided datasets")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the logged in user for the provided dataset", type: typeof(Dictionary<String, HashSet<String>>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Dictionary<Guid, HashSet<String>>> ContextGrantsDatasetMe(
			[FromQuery]
			[SwaggerParameter(description: "The dataset id to retrieve context grants for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("subject", "me").And("target", "dataset").And("id", id));

			if (id == null || id.Length == 0) return new Dictionary<Guid, HashSet<string>>();
			Dictionary<Guid, HashSet<String>> grants = await this._authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(id);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("user/{subjectId}/context-grants")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the provided user")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the logged in user", type: typeof(List<App.Common.Auth.ContextGrant>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<List<App.Common.Auth.ContextGrant>> ContextGrantsUserOther(
			[FromRoute]
			[SwaggerParameter(description: "The subject id of the user to retrieve context grants for", Required = true)]
			String subjectId)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("subject", subjectId));

			await this._authorizationService.AuthorizeForce(Permission.LookupContextGrantOther);

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(subjectId);
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);
			List<App.Common.Auth.ContextGrant> grants = await this._aaiService.LookupUserContextGrants(subjectIdentifier);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("group/{groupId}/context-grants")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the provided group")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the logged in user", type: typeof(List<App.Common.Auth.ContextGrant>))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<List<App.Common.Auth.ContextGrant>> ContextGrantsGroupOther(
			[FromRoute]
			[SwaggerParameter(description: "The group id of the user to retrieve context grants for", Required = true)]
			String groupId)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("group", groupId));

			await this._authorizationService.AuthorizeForce(Permission.LookupContextGrantOther);

			List<App.Common.Auth.ContextGrant> grants = await this._aaiService.LookupUserGroupContextGrants(groupId);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("user/{subjectId}/context-grants/collection")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the provided user relevant to the provided collections")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the provided user for the provided collection", type: typeof(Dictionary<String, HashSet<String>>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Dictionary<Guid, HashSet<String>>> ContextGrantsCollectionUserOther(
			[FromRoute]
			[SwaggerParameter(description: "The subject id of the user to retrieve context grants for", Required = true)]
			String subjectId,
			[FromQuery]
			[SwaggerParameter(description: "The collection id to retrieve context grants for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("subject", subjectId).And("target", "collection").And("id", id));

			await this._authorizationService.AuthorizeForce(Permission.LookupContextGrantOther);

			if (id == null || id.Length == 0) return new Dictionary<Guid, HashSet<string>>();

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(subjectId);
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);
			Dictionary<Guid, HashSet<String>> grants = await this._authorizationContentResolver.ContextRolesForCollectionOfUser(subjectIdentifier, id);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("group/{groupId}/context-grants/collection")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the provided user group relevant to the provided collections")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the provided user group for the provided collection", type: typeof(Dictionary<String, HashSet<String>>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Dictionary<Guid, HashSet<String>>> ContextGrantsCollectionGroupOther(
			[FromRoute]
			[SwaggerParameter(description: "The group id of the group to retrieve context grants for", Required = true)]
			String groupId,
			[FromQuery]
			[SwaggerParameter(description: "The collection id to retrieve context grants for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("group", groupId).And("target", "collection").And("id", id));

			await this._authorizationService.AuthorizeForce(Permission.LookupContextGrantOther);

			if (id == null || id.Length == 0) return new Dictionary<Guid, HashSet<string>>();
			Dictionary<Guid, HashSet<String>> grants = await this._authorizationContentResolver.ContextRolesForCollectionOfUserGroup(groupId, id);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("user/{subjectId}/context-grants/dataset")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the provided user relevant to the provided datasets")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the provided user for the provided dataset", type: typeof(Dictionary<String, HashSet<String>>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Dictionary<Guid, HashSet<String>>> ContextGrantsDatasetUserOther(
			[FromRoute]
			[SwaggerParameter(description: "The subject id of the user to retrieve context grants for", Required = true)]
			String subjectId,
			[FromQuery]
			[SwaggerParameter(description: "The dataset id to retrieve context grants for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("subject", subjectId).And("target", "dataset").And("id", id));

			await this._authorizationService.AuthorizeForce(Permission.LookupContextGrantOther);

			if (id == null || id.Length == 0) return new Dictionary<Guid, HashSet<string>>();

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(subjectId);
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);
			Dictionary<Guid, HashSet<String>> grants = await this._authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(subjectIdentifier, id);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpGet("group/{groupId}/context-grants/dataset")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve the assigned context grants for the provided user group relevant to the provided datasets")]
		[SwaggerResponse(statusCode: 200, description: "The context grants available for the provided user group for the provided dataset", type: typeof(Dictionary<String, HashSet<String>>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<Dictionary<Guid, HashSet<String>>> ContextGrantsDatasetGroupOther(
			[FromRoute]
			[SwaggerParameter(description: "The group id of the user group to retrieve context grants for", Required = true)]
			String groupId,
			[FromQuery]
			[SwaggerParameter(description: "The dataset id to retrieve context grants for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("group", groupId).And("target", "dataset").And("id", id));

			await this._authorizationService.AuthorizeForce(Permission.LookupContextGrantOther);

			if (id == null || id.Length == 0) return new Dictionary<Guid, HashSet<string>>();
			Dictionary<Guid, HashSet<String>> grants = await this._authorizationContentResolver.EffectiveContextRolesForDatasetOfUserGroup(groupId, id);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return grants;
		}

		[HttpPost("context-grants/user/{userId}/dataset/{datasetId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Add user to dataset context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user was added to the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task AddUserToDatasetContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user id to add to the provided context grant group", Required = true)]
			Guid userId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant dataset to add", Required = true)]
			Guid datasetId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("adding").And("userId", userId).And("datasetId", datasetId).And("role", role));

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(userId.ToString());
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			HashSet<string> contextRoles = await _authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(datasetId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.AddUserToContextGrantGroup);

			await this._aaiService.AssignDatasetGrantToUser(subjectIdentifier, datasetId, role);
			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpPost("context-grants/group/{groupId}/dataset/{datasetId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Add user group to dataset context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user group was added to the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task AddUserGroupToDatasetContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user group id to add to the provided context grant group", Required = true)]
			String groupId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant dataset to add", Required = true)]
			Guid datasetId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("adding").And("groupId", groupId).And("datasetId", datasetId).And("role", role));

			HashSet<string> contextRoles = await _authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(datasetId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.AddUserToContextGrantGroup);

			await this._aaiService.AssignDatasetGrantToUserGroup(groupId, datasetId, role);
			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpPost("context-grants/user/{userId}/collection/{collectionId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Add user to collection context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user was added to the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task AddUserToCollectionContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user id to add to the provided context grant group", Required = true)]
			Guid userId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant collection to add", Required = true)]
			Guid collectionId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("adding").And("userId", userId).And("collectionId", collectionId).And("role", role));

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(userId.ToString());
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			HashSet<string> contextRoles = await _authorizationContentResolver.ContextRolesForCollectionOfUser(collectionId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.AddUserToContextGrantGroup);

			await this._aaiService.AssignCollectionGrantToUser(subjectIdentifier, collectionId, role);
			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpPost("context-grants/group/{groupId}/collection/{collectionId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Add user group to collection context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user group was added to the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task AddUserGroupToCollectionContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user group id to add to the provided context grant group", Required = true)]
			String groupId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant collection to add", Required = true)]
			Guid collectionId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("adding").And("groupId", groupId).And("collectionId", collectionId).And("role", role));

			HashSet<string> contextRoles = await _authorizationContentResolver.ContextRolesForCollectionOfUser(collectionId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.AddUserToContextGrantGroup);

			await this._aaiService.AssignCollectionGrantToUserGroup(groupId, collectionId, role);
			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpDelete("context-grants/user/{userId}/dataset/{datasetId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Remove user from dataset context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user was removed from the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task RemoveUserFromDatasetContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user id to remove from the provided context grant group", Required = true)]
			Guid userId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant dataset to remove", Required = true)]
			Guid datasetId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("removing").And("userId", userId).And("datasetId", datasetId).And("role", role));

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(userId.ToString());
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			HashSet<string> contextRoles = await _authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(datasetId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.RemoveUserFromContextGrantGroup);

			await this._aaiService.UnassignDatasetGrantFromUser(subjectIdentifier, datasetId, role);
			this._accountingService.AccountFor(KnownActions.Delete, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpDelete("context-grants/group/{groupId}/dataset/{datasetId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Remove user group from dataset context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user group was removed from the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task RemoveUserGroupFromDatasetContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user group id to remove from the provided context grant group", Required = true)]
			String groupId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant dataset to remove", Required = true)]
			Guid datasetId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("removing").And("groupId", groupId).And("datasetId", datasetId).And("role", role));

			HashSet<string> contextRoles = await _authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(datasetId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.RemoveUserFromContextGrantGroup);

			await this._aaiService.UnassignDatasetGrantFromUserGroup(groupId, datasetId, role);
			this._accountingService.AccountFor(KnownActions.Delete, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpDelete("context-grants/user/{userId}/collection/{collectionId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Remove user from collection context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user was removed from the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task RemoveUserFromCollectionContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user id to remove from the provided context grant group", Required = true)]
			Guid userId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant collection to remove", Required = true)]
			Guid collectionId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("removing").And("userId", userId).And("collectionId", collectionId).And("role", role));

			String subjectIdentifier = await this._authorizationContentResolver.SubjectIdOfUserIdentifier(userId.ToString());
			if (String.IsNullOrEmpty(subjectIdentifier)) throw new DGValidationException(this._errors.UserSync.Code, this._errors.UserSync.Message);

			HashSet<string> contextRoles = await _authorizationContentResolver.ContextRolesForCollectionOfUser(collectionId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.RemoveUserFromContextGrantGroup);

			await this._aaiService.UnassignCollectionGrantFromUser(subjectIdentifier, collectionId, role);
			this._accountingService.AccountFor(KnownActions.Delete, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpDelete("context-grants/group/{groupId}/collection/{collectionId}/role/{role}")]
		[Authorize]
		[ModelStateValidationFilter]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Remove user group from collection context grant group")]
		[SwaggerResponse(statusCode: 200, description: "The user group was removed from the context grant group")]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task RemoveUserGroupFromCollectionContextGrant(
			[FromRoute]
			[SwaggerParameter(description: "The user group id to remove from the provided context grant group", Required = true)]
			String groupId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant collection to remove", Required = true)]
			Guid collectionId,
			[FromRoute]
			[SwaggerParameter(description: "The context grant role to add", Required = true)]
			String role)
		{
			this._logger.Debug(new MapLogEntry("removing").And("groupId", groupId).And("collectionId", collectionId).And("role", role));

			HashSet<string> contextRoles = await _authorizationContentResolver.ContextRolesForCollectionOfUser(collectionId);
			await this._authorizationService.AuthorizeOrAffiliatedContextForce(new AffiliatedContextResource(contextRoles), Permission.RemoveUserFromContextGrantGroup);

			await this._aaiService.UnassignCollectionGrantFromUserGroup(groupId, collectionId, role);
			this._accountingService.AccountFor(KnownActions.Delete, KnownResources.ContextGrantAssignment.AsAccountable());
		}

		[HttpGet("context-grants/dataset")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Retrieve user and user group rights for the provided datasets")]
		[SwaggerResponse(statusCode: 200, description: "The dataset rights visible to the caller", type: typeof(List<DatasetContextGrants>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The caller is not permitted to retrieve the requested rights", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<ActionResult<List<DatasetContextGrants>>> ContextGrantsDataset(
			[FromQuery]
			[SwaggerParameter(description: "The dataset ids to retrieve rights for", Required = true)]
			Guid[] id)
		{
			this._logger.Debug(new MapLogEntry("context-grants").And("target", "dataset").And("id", id));

			if (id == null || id.Length == 0 || id.Any(x => x == Guid.Empty)) return new List<DatasetContextGrants>();

			HashSet<Guid> datasetIds = id.ToHashSet();
			List<DatasetContextGrants> result = null;
			
			if (await this._authorizationContentResolver.HasPermission(Permission.LookupDatasetContextGrants))
			{
				result = await this._authorizationContentResolver.RetrieveAllDatasetContextGrants(datasetIds);
			}
			else
			{
				result = await this._authorizationContentResolver.RetrieveEffectiveDatasetContextGrants(datasetIds, Permission.LookupDatasetContextGrants);
				if (result.Count == 0) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}
			this._accountingService.AccountFor(KnownActions.Query, KnownResources.ContextGrantAssignment.AsAccountable());

			return result;
		}
	}
}
