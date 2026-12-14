using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Censor;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Json;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using Cite.WebTools.Validation;
using DataGEMS.Gateway.Api.Model;
using DataGEMS.Gateway.Api.Model.Lookup;
using DataGEMS.Gateway.Api.OpenApi;
using DataGEMS.Gateway.Api.Transaction;
using DataGEMS.Gateway.Api.Validation;
using DataGEMS.Gateway.App.Accounting;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.Censor;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.Model;
using DataGEMS.Gateway.App.Model.Builder;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.DataManagement;
using DataGEMS.Gateway.App.Service.DatasetLinking;
using DataGEMS.Gateway.App.Service.TaskOrchestrator;
using DataGEMS.Gateway.App.Service.WorkflowProcess;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Swashbuckle.AspNetCore.Annotations;
using DataGEMS.Gateway.Api.Exception;

namespace DataGEMS.Gateway.Api.Controllers
{
	[Route("api/dataset")]
	public class DatasetController : ControllerBase
	{
		private readonly CensorFactory _censorFactory;
		private readonly QueryFactory _queryFactory;
		private readonly BuilderFactory _builderFactory;
		private readonly ILogger<DatasetController> _logger;
		private readonly IAccountingService _accountingService;
		private readonly ErrorThesaurus _errors;
		private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;
		private readonly IWorkflowProcessService _workflowProcessService;
		private readonly ITaskOrchestratorService _taskOrchestratorService;
		private readonly IDatasetLinkingService _datasetLinkingService;
		private readonly JsonHandlingService _jsonHandlingService;

		public DatasetController(
			CensorFactory censorFactory,
			QueryFactory queryFactory,
			BuilderFactory builderFactory,
			ILogger<DatasetController> logger,
			IAccountingService accountingService,
			IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
			ErrorThesaurus errors,
			IWorkflowProcessService workflowProcessService,
			ITaskOrchestratorService taskOrchestratorService,
			IDatasetLinkingService datasetLinkingService,
			JsonHandlingService jsonHandlingService)
		{
			this._censorFactory = censorFactory;
			this._queryFactory = queryFactory;
			this._builderFactory = builderFactory;
			this._logger = logger;
			this._accountingService = accountingService;
			this._localizer = localizer;
			this._errors = errors;
			this._workflowProcessService = workflowProcessService;
			this._taskOrchestratorService = taskOrchestratorService;
			this._datasetLinkingService = datasetLinkingService;
			this._jsonHandlingService = jsonHandlingService;
		}

		[HttpPost("query")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(DatasetLookup.QueryValidator), "lookup")]
		[SwaggerOperation(Summary = "Query datasets")]
		[SwaggerResponse(statusCode: 200, description: "The list of matching datasets along with the count", type: typeof(QueryResult<App.Model.Dataset>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: data-model-management, dataset-recsys, dataset-packaging, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: data-model-management, dataset-recsys, dataset-packaging, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<QueryResult<App.Model.Dataset>> Query(
			[FromBody]
			[SwaggerRequestBody(description: "The query predicates. The maximum number of results to return is 100.", Required = true)] 
			DatasetLookup lookup)
		{
			this._logger.Debug(new MapLogEntry("querying").And("type", nameof(App.Model.Dataset)).And("lookup", lookup));

			IFieldSet censoredFields = await this._censorFactory.Censor<DatasetCensor>().Censor(lookup.Project, CensorContext.AsCensor());
			if (lookup.Project.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			DatasetHttpQuery query = lookup.Enrich(this._queryFactory);
			DatasetHttpQuery.QueryResult queryResult = await query.CollectAsync();
			int count = (lookup.Metadata != null && lookup.Metadata.CountAll) ? queryResult.Total : queryResult.Count;
			List<App.Model.Dataset> models = await this._builderFactory.Builder<DatasetBuilder>().Authorize(AuthorizationFlags.Any).Build(censoredFields, queryResult.Items);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.Dataset.AsAccountable());

			return new QueryResult<App.Model.Dataset>(models, count);
		}

		[HttpGet("{id}")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Lookup dataset by id")]
		[SwaggerResponse(statusCode: 200, description: "The matching dataset", type: typeof(QueryResult<App.Model.Dataset>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "Could not locate item with the provided id", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: data-model-management, dataset-recsys, dataset-packaging, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: data-model-management, dataset-recsys, dataset-packaging, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.Dataset> Get(
			[FromRoute]
			[SwaggerParameter(description: "The id of the item to lookup", Required = true)] 
			Guid id, 
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.Dataset)).And("id", id).And("fields", fieldSet));

			IFieldSet censoredFields = await this._censorFactory.Censor<DatasetCensor>().Censor(fieldSet, CensorContext.AsCensor(), datasetId: id);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			DatasetHttpQuery query = this._queryFactory.Query<DatasetHttpQuery>().Ids(id);
			App.Service.DataManagement.Model.Dataset data = ((await query.CollectAsync()))?.Items.FirstOrDefault();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", id, nameof(App.Model.Dataset)]);
			App.Model.Dataset model = await this._builderFactory.Builder<DatasetBuilder>().Authorize(AuthorizationFlags.Any).Build(censoredFields, data);
			if (model == null) throw new DGNotFoundException(this._localizer["general_notFound", id, nameof(App.Model.Dataset)]);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.Dataset.AsAccountable());

			return model;
		}

		[HttpGet("{id}/properties")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Lookup the properties of a dataset, deconstructed from its profile")]
		[SwaggerResponse(statusCode: 200, description: "The requested properties of the dataset. Only the properties requested through the f parameter are populated", type: typeof(App.Model.DeconstructedDatasetAnalyticalPattern))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request, e.g. a malformed dataset id", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The caller does not hold the BrowseDataset permission, neither globally nor through a context grant on the dataset", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "Could not locate a dataset with the provided id", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: data-model-management, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error, including the dataset having no profile yet (it has not been profiled) or an unreadable profile", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: data-model-management, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.DeconstructedDatasetAnalyticalPattern> GetProperties(
			[FromRoute]
			[SwaggerParameter(description: "The id of the dataset whose properties to lookup", Required = true)]
			Guid id,
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The properties to include in the response model, repeated once per property. Nested properties are qualified with '.' (e.g. recordSets.fields.name). See the operation description for the full list of available properties", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.DeconstructedDatasetAnalyticalPattern)).And("id", id).And("fields", fieldSet));

			IFieldSet censoredFields = await this._censorFactory.Censor<DeconstructedDatasetAnalyticalPatternCensor>().Censor(fieldSet, CensorContext.AsCensor(), id);
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			DatasetHttpQuery query = this._queryFactory.Query<DatasetHttpQuery>().Ids(id);
			App.Service.DataManagement.Model.Dataset data = ((await query.CollectAsync()))?.Items.FirstOrDefault();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", id, nameof(App.Model.Dataset)]);
			if (data.ProfileRaw == null) throw new DGApplicationException(this._localizer["dataset_noProfile", id]);

			AnalyticalPattern profile = this._jsonHandlingService.FromJsonSafe<AnalyticalPattern>(this._jsonHandlingService.ToJsonSafe(data.ProfileRaw));
			if (profile == null) throw new DGApplicationException(this._localizer["dataset_noProfile", id]);
			App.Model.DeconstructedDatasetAnalyticalPattern model = await this._builderFactory.Builder<DeconstructedDatasetAnalyticalPatternBuilder>().Build(censoredFields, profile);
			if (model == null) throw new DGNotFoundException(this._localizer["general_notFound", id, nameof(App.Model.Dataset)]);

			this._accountingService.AccountFor(KnownActions.Query, KnownResources.Dataset.AsAccountable());

			return model;
		}

		[HttpPost("update")]
		[Authorize]
		[ValidationFilter(typeof(App.Model.DatasetPersist.PersistValidator), "model")]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Update dataset")]
		[SwaggerResponse(statusCode: 200, description: "The updated dataset", type: typeof(QueryResult<App.Model.Dataset>))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 404, description: "Could not locate item with the provided id", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: data-model-management, dataset-recsys, dataset-packaging, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: data-model-management, dataset-recsys, dataset-packaging, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<App.Model.Dataset> Update(
			[FromBody]
			[SwaggerParameter(description: "The model to update", Required = true)]
			DatasetPersist model,

			[FromQuery]
			[ModelBinder(Name = "f")]
			[SwaggerParameter(description: "The fields to include in the response model", Required = true)]
			[LookupFieldSetQueryStringOpenApi]
			IFieldSet fieldSet)
		{
			this._logger.Debug(new MapLogEntry("update").And("type", nameof(App.Model.Dataset)).And("model", model).And("fields", fieldSet));

			IFieldSet censoredFields = await this._censorFactory.Censor<DatasetCensor>().Censor(fieldSet, CensorContext.AsCensor());
			if (fieldSet.CensoredAsUnauthorized(censoredFields)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);

			Dataset returnModel = await this._taskOrchestratorService.UpdateDatasetAsync(model, censoredFields);

			this._accountingService.AccountFor(KnownActions.Persist, KnownResources.Dataset.AsAccountable());

			return returnModel;
		}

		[HttpPost("linking/refinement")]
		[Authorize]
		[ModelStateValidationFilter]
		[ValidationFilter(typeof(App.Model.DatasetLinkingRefinement.LinkingRefinementValidator), "model")]
		[ServiceFilter(typeof(AppTransactionFilter))]
		[SwaggerOperation(Summary = "Refine dataset linking")]
		[SwaggerResponse(statusCode: 200, description: "The refined linking result", type: typeof(string))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dataset-linking, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dataset-linking, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<string> LinkingRefinement(
			[FromBody]
			[SwaggerRequestBody(description: "The dataset linking refinement to apply", Required = true)]
			App.Model.DatasetLinkingRefinement model)
		{
			this._logger.Debug(new MapLogEntry("linking-refinement").And("model", model));
			string result = await this._datasetLinkingService.RefineLinkingAsync(model);
			this._accountingService.AccountFor(KnownActions.LinkingRefinement, KnownResources.Dataset.AsAccountable());
			return result;
		}

		[HttpPost("linking/status")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Get dataset linking status")]
		[SwaggerResponse(statusCode: 200, description: "The status of the linking job", type: typeof(DatasetLinkingStatus))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dataset-linking, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dataset-linking, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<DatasetLinkingStatus> GetLinkingStatus(
			[FromBody]
			[SwaggerParameter(description: "The id of the job", Required = true)]
			string id)
		{ 
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.Dataset)).And("id", id));

			DatasetLinkingStatus result = await this._datasetLinkingService.GetJobStatusByIdAsync(id);

			this._accountingService.AccountFor(KnownActions.LinkingStatus, KnownResources.Dataset.AsAccountable());

			return result;
		}

		[HttpPost("linking/result")]
		[Authorize]
		[ModelStateValidationFilter]
		[SwaggerOperation(Summary = "Get dataset linking result")]
		[SwaggerResponse(statusCode: 200, description: "The matching dataset", type: typeof(string))]
		[SwaggerResponse(statusCode: 400, description: "Validation problem with the request", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 401, description: "The request is not authenticated", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 403, description: "The requested operation is not permitted based on granted permissions", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 415, description: "The request was sent with a content type other than application/json", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 424, description: "An underpinning service failed: dataset-linking, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 500, description: "Internal error", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[SwaggerResponse(statusCode: 502, description: "An underpinning service returned a response that does not match the expected model: dataset-linking, dg-aai", type: typeof(ErrorHandlingMiddleware.ErrorResponse))]
		[Consumes(System.Net.Mime.MediaTypeNames.Application.Json)]
		[Produces(System.Net.Mime.MediaTypeNames.Application.Json)]
		public async Task<string> GetLinkingResult(
			[FromBody]
			[SwaggerParameter(description: "The id of the job", Required = true)]
			string id)
		{
			this._logger.Debug(new MapLogEntry("get").And("type", nameof(App.Model.Dataset)).And("id", id));

			string result = await this._datasetLinkingService.GetJobByIdAsync(id);

			this._accountingService.AccountFor(KnownActions.LinkingResult, KnownResources.Dataset.AsAccountable());

			return result;
		}
	}
}
