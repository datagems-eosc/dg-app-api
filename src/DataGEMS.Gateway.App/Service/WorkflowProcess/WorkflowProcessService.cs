using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Deleter;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Json;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Event;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.Model;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.AAI;
using DataGEMS.Gateway.App.Service.Airflow;
using DataGEMS.Gateway.App.Service.Storage;
using DataGEMS.Gateway.App.Service.WorkflowProcess.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Service.WorkflowProcess
{
	public class WorkflowProcessService : IWorkflowProcessService
	{
		private readonly BuilderFactory _builderFactory;
		private readonly DeleterFactory _deleterFactory;
		private readonly QueryFactory _queryFactory;
		private readonly IStringLocalizer<Resources.MySharedResources> _localizer;
		private readonly IAuthorizationService _authorizationService;
		private readonly IAuthorizationContentResolver _authorizationContentResolver;
		private readonly IStorageService _storageService;
		private readonly ILogger<WorkflowProcessService> _logger;
		private readonly WorkflowProcessConfig _config;
		private readonly ErrorThesaurus _errors;
		private readonly EventBroker _eventBroker;
		private readonly IAAIService _aaiService;
		private readonly IAirflowService _airflowService;
		private readonly JsonHandlingService _jsonHandlingService;
		private readonly Data.AppDbContext _dbContext;
		private readonly AAIConfig _aAIConfig;

		public WorkflowProcessService(
			ILogger<WorkflowProcessService> logger,
			BuilderFactory builderFactory,
			DeleterFactory deleterFactory,
			QueryFactory queryFactory,
			IAAIService aaiService,
			WorkflowProcessConfig config,
			IStorageService storageService,
			IAuthorizationService authorizationService,
			IAuthorizationContentResolver authorizationContentResolver,
			IStringLocalizer<Resources.MySharedResources> localizer,
			ErrorThesaurus errors,
			EventBroker eventBroker,
			IAirflowService airflowService,
			JsonHandlingService jsonHandlingService,
			Data.AppDbContext dbContext,
			AAIConfig aAIConfig)
		{
			this._logger = logger;
			this._builderFactory = builderFactory;
			this._deleterFactory = deleterFactory;
			this._queryFactory = queryFactory;
			this._aaiService = aaiService;
			this._storageService = storageService;
			this._config = config;
			this._authorizationService = authorizationService;
			this._authorizationContentResolver = authorizationContentResolver;
			this._localizer = localizer;
			this._errors = errors;
			this._eventBroker = eventBroker;
			this._airflowService = airflowService;
			this._jsonHandlingService = jsonHandlingService;
			this._dbContext = dbContext;
			this._aAIConfig = aAIConfig;
		}

		public async Task<WorkflowProcessConfig> BrowseWorkflowProcessConfig()
		{
			this._logger.Debug(new MapLogEntry("browse-workflow-process-config"));
			List<Guid> datasetIds = await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.BrowseWorkflowProcessConfig);
			if (datasetIds == null || datasetIds.Count == 0) await this._authorizationService.AuthorizeForce(Permission.BrowseWorkflowProcessConfig);

			return this._config;
		}

		private async Task AutoAssignNewDatasetRoles(Guid datasetId)
		{
			if (this._aAIConfig.AutoAssignGrantsOnNewDataset == null || this._aAIConfig.AutoAssignGrantsOnNewDataset.Count == 0) return;

			string subjectId = await this._authorizationContentResolver.SubjectIdOfCurrentUser();
			await this._aaiService.BootstrapUserContextGrants(subjectId);
			await this._aaiService.AssignDatasetGrantToUser(subjectId, datasetId, this._aAIConfig.AutoAssignGrantsOnNewDataset);
		}

		public async Task UpdateWorkflowProcessStep(WorkflowProcessStepPersist model)
		{
			this._logger.Debug(new MapLogEntry("update-workflow-process-step").And("model", model));
			await this._authorizationService.AuthorizeForce(Permission.EditWorkflowProcessStep);

			Data.WorkflowProcessStep data = await this._queryFactory.Query<WorkflowProcessStepQuery>().Ids(model.Id.Value).FirstAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			data.UpdatedAt = DateTime.UtcNow;
			data.Status = model.Status.Value;
			data.WorkflowTaskInstanceDetails += model.WorkflowTaskInstanceDetails + "\n";
			this._dbContext.Update(data);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessStepTouched(data.Id);

			if (model.Status.Value == Common.Enum.WorkflowProcessStatus.Failed)
			{
				Data.WorkflowProcess workflowProcess = await this._queryFactory.Query<WorkflowProcessQuery>().Ids(data.ProcessId).FirstAsync();
				workflowProcess.Status = Common.Enum.WorkflowProcessStatus.Failed;
				workflowProcess.UpdatedAt = DateTime.UtcNow;
				this._dbContext.Update(workflowProcess);
				await this._dbContext.SaveChangesAsync();
				this._eventBroker.EmitWorkflowProcessTouched(workflowProcess.Id);
			}
		}

		/// <summary>
		/// Handles the finalization of a step that belongs to a standalone process instead of the onboarding chain, where there is no next step to start.
		/// Returns false when the process is an onboarding one, so the caller must continue with the next step of the chain.
		/// </summary>
		private async Task<Boolean> FinalizeStandaloneFlow(WorkflowProcessStepPersist model)
		{
			Data.WorkflowProcess process = await this._queryFactory.Query<WorkflowProcessQuery>().Ids(model.ProcessId.Value).FirstAsync();
			if (process == null) throw new DGNotFoundException(this._localizer["general_notFound", model.ProcessId.Value, nameof(App.Model.WorkflowProcess)]);

			WorkflowProcessConfig.WorkflowProcessConfigItem onboarding = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			if (process.ProcessId == onboarding?.Id) return false;

			//A failed step has already failed the process, and an ended process is terminal
			if (model.Status.Value != Common.Enum.WorkflowProcessStatus.Succeeded || process.Status != Common.Enum.WorkflowProcessStatus.InProgress) return true;

			process.Status = Common.Enum.WorkflowProcessStatus.Succeeded;
			process.UpdatedAt = DateTime.UtcNow;
			this._dbContext.Update(process);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessTouched(process.Id);
			return true;
		}

		public async Task FinilizeOnboardingStep(WorkflowProcessStepPersist model, DatasetProfiling profiling)
		{
			await this.UpdateWorkflowProcessStep(model);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			List<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order).ToList();

			Data.WorkflowProcessStep data = await this._queryFactory.Query<WorkflowProcessStepQuery>().ProcessIds(model.ProcessId.Value).StepIds(steps[1].Id).FirstAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			await this.ExecuteProfiling(new ProfilingModel
			{
				DatabaseName = profiling.DatabaseName,
				DatasetId = profiling.Id.Value,
				Kind = profiling.DataStoreKind.Value
			}, data.ProcessId, data.Id, data.StepId, steps[1].TaskId);
		}

		public async Task FinilizeProfilingStep(WorkflowProcessStepPersist model, Guid datasetId)
		{
			await this.UpdateWorkflowProcessStep(model);
			if (await this.FinalizeStandaloneFlow(model)) return;

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			List<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order).ToList();

			Data.WorkflowProcessStep data = await this._queryFactory.Query<WorkflowProcessStepQuery>().ProcessIds(model.ProcessId.Value).StepIds(steps[2].Id).FirstAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			await this.ExecuteLinkingReport(datasetId, data.ProcessId, data.Id, data.StepId, steps[2].TaskId);
		}

		public async Task FinilizeLinkingReportStep(WorkflowProcessStepPersist model, Guid datasetId)
		{
			await this.UpdateWorkflowProcessStep(model);
			if (await this.FinalizeStandaloneFlow(model)) return;

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			List<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order).ToList();

			Data.WorkflowProcessStep data = await this._queryFactory.Query<WorkflowProcessStepQuery>().ProcessIds(model.ProcessId.Value).StepIds(steps[3].Id).FirstAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			await this.ExecutePackaging(datasetId, data.ProcessId, data.Id, data.StepId, steps[3].TaskId);
		}

		public async Task FinilizePackagingStep(WorkflowProcessStepPersist model, Guid datasetId)
		{
			await this.UpdateWorkflowProcessStep(model);
			if (await this.FinalizeStandaloneFlow(model)) return;

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			List<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order).ToList();

			Data.WorkflowProcessStep data = await this._queryFactory.Query<WorkflowProcessStepQuery>().ProcessIds(model.ProcessId.Value).StepIds(steps[4].Id).FirstAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			await this.ExecuteRecommendationRegistering(datasetId, data.ProcessId, data.Id, data.StepId, steps[4].TaskId);
		}

		public async Task FinilizeRecommendationStep(WorkflowProcessStepPersist model, Guid datasetId)
		{
			await this.UpdateWorkflowProcessStep(model);
			if (await this.FinalizeStandaloneFlow(model)) return;

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			List<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order).ToList();

			Data.WorkflowProcessStep data = await this._queryFactory.Query<WorkflowProcessStepQuery>().ProcessIds(model.ProcessId.Value).StepIds(steps[5].Id).FirstAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			await this.ExecuteCddIngestion(datasetId, data.ProcessId, data.Id, data.StepId, steps[5].TaskId);
		}

		public async Task FinilizeCddIngestionStep(WorkflowProcessStepPersist model, Guid datasetId)
		{
			await this.UpdateWorkflowProcessStep(model);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			Data.WorkflowProcess process = await this._queryFactory.Query<WorkflowProcessQuery>().Ids(model.ProcessId.Value).FirstAsync();
			if (process == null) throw new DGNotFoundException(this._localizer["general_notFound", model.ProcessId.Value, nameof(App.Model.WorkflowProcess)]);
			process.Status = Common.Enum.WorkflowProcessStatus.Succeeded;
			process.UpdatedAt = DateTime.UtcNow;
			this._dbContext.Update(process);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessTouched(process.Id);
		}

		public async Task<App.Model.WorkflowProcess> ExecuteOnboardingFlow(DatasetPersist model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-onboarding-flow").And("profilingModel", model).And("fields", fields));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetOnboarding);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding);
			Guid datasetId = model.DataLocations.Any(x => x.Kind == Common.DataLocationKind.Staged) ? Guid.Parse(model.DataLocations.First(x => x.Kind == Common.DataLocationKind.Staged).Location) : Guid.NewGuid();
			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration, datasetId);

			try
			{
				await this.ExecuteOnboarding(
					model: model, 
					id: stepData.First().Id, 
					processId: data.Id, 
					stepId: stepData.First().StepId, 
					identifyingTag: steps.First().TaskId, 
					datasetId: datasetId);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}
			await this.AutoAssignNewDatasetRoles(datasetId);
			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task<App.Model.WorkflowProcess> ExecuteProfilingFlow(DatasetProfiling model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-profiling-flow").And("profilingModel", model).And("fields", fields));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetProfiling);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetProfiling);
			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration, model.Id.Value);

			try
			{
				await this.ExecuteProfiling(new ProfilingModel
				{
					DatabaseName = model.DatabaseName,
					DatasetId = model.Id.Value,
					Kind = model.DataStoreKind.Value,
				}, processId: data.Id, stepId: stepData.First().Id, stepIdentifier: stepData.First().StepId, identifyingTag: steps.First().TaskId);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}

			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task<App.Model.WorkflowProcess> ExecuteLinkingReportFlow(DatasetLinkingReport model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-linking-report-flow").And("fields", fields));
			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetLinkingReport);
			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetLinkingReport);
			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration);
			try
			{
				await this.ExecuteLinkingReport(model.Id.Value, processId: data.Id, stepId: stepData.First().Id, stepIdentifier: stepData.First().StepId, identifyingTag: steps.First().TaskId);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}
			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task<App.Model.WorkflowProcess> ExecutePackagingFlow(App.Model.DatasetPackaging model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-packaging-flow").And("DatasetPackaging", model).And("fields", fields));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetPackaging);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetPackaging);
			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration, model.Id.Value);

			try
			{
				await this.ExecutePackaging(model.Id.Value, processId: data.Id, stepId: stepData.First().Id, stepIdentifier: stepData.First().StepId, identifyingTag: steps.First().TaskId);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}

			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task<App.Model.WorkflowProcess> ExecuteRecommendationFlow(App.Model.DatasetRecommendationRegistering model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-recommendation-registering-flow").And("DatasetRecommendationRegistering", model).And("fields", fields));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetRecommendationRegistering);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetRecommendationRegistering);
			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration, model.Id.Value);

			try
			{
				await this.ExecuteRecommendationRegistering(model.Id.Value, processId: data.Id, stepId: stepData.First().Id, stepIdentifier: stepData.First().StepId, identifyingTag: steps.First().TaskId);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}

			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task<App.Model.WorkflowProcess> ExecuteCddIngestionFlow(App.Model.DatasetCddIngest model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-cdd-ingestion-flow").And("DatasetCddIngest", model).And("fields", fields));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetCddIngest);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.CDD_Ingest);
			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration, model.Id.Value);

			try
			{
				await this.ExecuteCddIngestion(model.Id.Value, processId: data.Id, stepId: stepData.First().Id, stepIdentifier: stepData.First().StepId, identifyingTag: steps.First().TaskId);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}

			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task<App.Model.WorkflowProcess> ExecuteMetadataUpdateFlow(DatasetMetadataUpdate model, IFieldSet fields = null)
		{
			this._logger.Debug(new MapLogEntry("execute-metadata-update-flow").And("model", model).And("fields", fields));

			Guid datasetId = model.Id.Value;
			if (!await this._authorizationContentResolver.HasPermission(Permission.EditDataset))
			{
				List<Guid> datasetIds = await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.EditDataset);
				if (datasetIds == null || !datasetIds.Contains(datasetId)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetMetadataUpdate);
			if (configuration == null) throw new DGApplicationException(this._errors.SystemError.Code, $"no workflow process configured for kind {Common.WorkflowProcessKind.DatasetMetadataUpdate}");

			App.Model.Dataset current = await this.LoadDatasetMetadata(datasetId);

			if (!String.Equals(current.Status, Common.Enum.DatasetState.Ready.ToString(), StringComparison.OrdinalIgnoreCase))
				throw new DGConflictException(this._errors.ProcessConflict.Code, String.Format(this._errors.ProcessConflict.Message, datasetId, $"its status is '{current.Status}' instead of 'ready'"));

			List<Data.WorkflowProcess> datasetProcesses = await this._queryFactory.Query<WorkflowProcessQuery>().DatasetIds(datasetId).CollectAsync();

			//Every onboarding process of the dataset must have ended, either succeeded or failed
			HashSet<Guid> onboardingProcessIds = this._config.Items.Where(x => x.Kind == Common.WorkflowProcessKind.DatasetOnboarding).Select(x => x.Id).ToHashSet();
			if (datasetProcesses.Any(x => onboardingProcessIds.Contains(x.ProcessId) && x.Status != Common.Enum.WorkflowProcessStatus.Succeeded && x.Status != Common.Enum.WorkflowProcessStatus.Failed))
				throw new DGConflictException(this._errors.ProcessConflict.Code, String.Format(this._errors.ProcessConflict.Message, datasetId, "its onboarding process has not finished"));

			if (datasetProcesses.Any(x => x.Status == Common.Enum.WorkflowProcessStatus.InProgress))
				throw new DGConflictException(this._errors.ProcessConflict.Code, String.Format(this._errors.ProcessConflict.Message, datasetId, "another workflow process for it is in progress"));

			MetadataUpdateValues values = MetadataUpdateValues.FromRequest(model);

			(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData) = await this.PersistFlow(configuration, datasetId);

			try
			{
				Data.WorkflowProcessStep firstStepData = stepData.First(x => x.StepId == steps.First().Id);
				await this.StartPendingStep(firstStepData);
				await this.TriggerMetadataUpdateStep(steps.First(), firstStepData, values, data.Id);
			}
			catch
			{
				await PersistFailedFlow(data, stepData);
				throw;
			}

			App.Model.WorkflowProcess persisted = await this._builderFactory.Builder<App.Model.Builder.WorkflowProcessBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.WorkflowProcess.Id)), data);
			return persisted;
		}

		public async Task FinilizeMetadataUpdateStep(WorkflowProcessStepPersist model, Guid datasetId, WorkflowMetadataUpdateStepFinalize.MetadataValues metadata)
		{
			this._logger.Debug(new MapLogEntry("finalize-metadata-update-step").And("model", model).And("datasetId", datasetId).And("metadata", metadata));
			await this._authorizationService.AuthorizeForce(Permission.EditWorkflowProcessStep);

			WorkflowProcessConfig.WorkflowProcessConfigItem configuration = this._config.Items.FirstOrDefault(x => x.Kind == Common.WorkflowProcessKind.DatasetMetadataUpdate);
			Data.WorkflowProcess process = await this._queryFactory.Query<WorkflowProcessQuery>().Ids(model.ProcessId.Value).FirstAsync();
			if (process == null || configuration == null || process.ProcessId != configuration.Id || process.DatasetId != datasetId)
				throw new DGNotFoundException(this._localizer["general_notFound", model.ProcessId.Value, nameof(App.Model.WorkflowProcess)]);

			Data.WorkflowProcessStep reportedStepData = await this._queryFactory.Query<WorkflowProcessStepQuery>().Ids(model.Id.Value).FirstAsync();
			if (reportedStepData == null || reportedStepData.ProcessId != process.Id)
				throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			List<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order).ToList();
			int reportedIndex = steps.FindIndex(x => x.Id == reportedStepData.StepId);
			if (reportedIndex < 0) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.WorkflowProcessStep)]);

			//A late or repeated callback for a process that has already ended: keep its diagnostics, but a failed or succeeded process is terminal,
			//so neither the process nor its steps change status and no further step is started
			if (process.Status != Common.Enum.WorkflowProcessStatus.InProgress)
			{
				this._logger.Warning(new MapLogEntry("ignoring metadata update step callback of ended process").And("processId", process.Id).And("processStatus", process.Status).And("stepId", reportedStepData.Id).And("reportedStatus", model.Status));
				reportedStepData.UpdatedAt = DateTime.UtcNow;
				reportedStepData.WorkflowTaskInstanceDetails += model.WorkflowTaskInstanceDetails + "\n";
				this._dbContext.Update(reportedStepData);
				await this._dbContext.SaveChangesAsync();
				this._eventBroker.EmitWorkflowProcessStepTouched(reportedStepData.Id);
				return;
			}

			await this.UpdateWorkflowProcessStep(model);
			if (model.Status.Value != Common.Enum.WorkflowProcessStatus.Succeeded) return;

			//The step after the reported one, not the first pending one: a repeated callback of an earlier step must not jump ahead
			WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep nextStep = reportedIndex + 1 < steps.Count ? steps[reportedIndex + 1] : null;
			List<Data.WorkflowProcessStep> stepData = await this._queryFactory.Query<WorkflowProcessStepQuery>().ProcessIds(process.Id).CollectAsync();

			if (nextStep == null)
			{
				Boolean allDone = stepData.All(x => x.Status == Common.Enum.WorkflowProcessStatus.Succeeded);
				process.Status = allDone ? Common.Enum.WorkflowProcessStatus.Succeeded : Common.Enum.WorkflowProcessStatus.Failed;
				process.UpdatedAt = DateTime.UtcNow;
				this._dbContext.Update(process);
				await this._dbContext.SaveChangesAsync();
				this._eventBroker.EmitWorkflowProcessTouched(process.Id);
				return;
			}

			Data.WorkflowProcessStep nextStepData = stepData.First(x => x.StepId == nextStep.Id);
			//A repeated callback of the reported step finds the next step already started
			if (!await this.StartPendingStep(nextStepData))
			{
				this._logger.Warning(new MapLogEntry("ignoring repeated metadata update step callback").And("processId", process.Id).And("stepId", reportedStepData.Id).And("nextStepId", nextStepData.Id));
				return;
			}

			try
			{
				//Every step gets the same arguments: pass on the ones the finished step reported back
				await this.TriggerMetadataUpdateStep(nextStep, nextStepData, MetadataUpdateValues.FromStepMetadata(datasetId, metadata), process.Id);
			}
			catch (System.Exception ex)
			{
				//Do not rethrow: the reported step must stay recorded, only the remaining flow fails
				this._logger.Error(ex, "could not trigger metadata update step {taskId} of process {processId}", nextStep.TaskId, process.Id);
				await this.PersistFailedFlow(process, [nextStepData]);
			}
		}

		/// <summary>
		/// Moves the step from Pending to InProgress, only if it is still pending. The conditional update locks the row,
		/// so when two callbacks race to start the same step, only one of them gets true.
		/// </summary>
		private async Task<Boolean> StartPendingStep(Data.WorkflowProcessStep stepData)
		{
			DateTime now = DateTime.UtcNow;
			int started = await this._dbContext.WorkflowProcessSteps
				.Where(x => x.Id == stepData.Id && x.Status == Common.Enum.WorkflowProcessStatus.Pending)
				.ExecuteUpdateAsync(x => x
					.SetProperty(s => s.Status, Common.Enum.WorkflowProcessStatus.InProgress)
					.SetProperty(s => s.UpdatedAt, now));
			if (started == 0) return false;

			stepData.Status = Common.Enum.WorkflowProcessStatus.InProgress;
			stepData.UpdatedAt = now;
			this._eventBroker.EmitWorkflowProcessStepTouched(stepData.Id);
			return true;
		}

		private async Task<App.Model.Dataset> LoadDatasetMetadata(Guid datasetId)
		{
			IFieldSet fields = new FieldSet(
				nameof(App.Model.Dataset.Id),
				nameof(App.Model.Dataset.Status));
			List<DataManagement.Model.Dataset> datas = (await this._queryFactory.Query<DatasetHttpQuery>().Ids(datasetId).CollectAsync(fields))?.Items ?? [];
			if (datas.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", datasetId, nameof(App.Model.Dataset)]);
			if (datas.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", datasetId, nameof(App.Model.Dataset)]);
			return await this._builderFactory.Builder<App.Model.Builder.DatasetBuilder>().Build(fields, datas.First());
		}

		private async Task TriggerMetadataUpdateStep(
			WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep step,
			Data.WorkflowProcessStep stepData,
			MetadataUpdateValues values,
			Guid processId)
		{
			this._logger.Debug(new MapLogEntry("trigger-metadata-update-step").And("datasetId", values.Id).And("processId", processId).And("taskId", step.TaskId));

			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>().Kinds(step.Kind).ExcludeStaled(true).CollectAsync();
			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", step.Kind, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", step.Kind, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.First();

			_ = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = values.Id,
					name = values.Name,
					description = values.Description,
					headline = values.Headline,
					fields_of_science = values.FieldsOfScience,
					languages = values.Languages,
					keywords = values.Keywords,
					countries = values.Countries,
					url = values.Url,
					cite_as = values.CiteAs,
					license = values.License,
					workflow_process_step_information = new
					{
						id = stepData.Id,
						step_id = stepData.StepId,
						process_id = processId,
					},
				}
			}, new FieldSet
			{
				Fields = [nameof(App.Model.WorkflowExecution.Id), nameof(App.Model.WorkflowExecution.WorkflowId),]
			});
		}

		private async Task PersistFailedFlow(Data.WorkflowProcess data, List<Data.WorkflowProcessStep> stepData)
		{
			DateTime now = DateTime.UtcNow;
			foreach (var item in stepData)
			{
				item.Status = Common.Enum.WorkflowProcessStatus.Failed;
				item.UpdatedAt = now;
			}
			this._dbContext.UpdateRange(stepData);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessStepTouched(stepData.Select(x => x.Id));

			data.Status = Common.Enum.WorkflowProcessStatus.Failed;
			data.UpdatedAt = now;
			this._dbContext.Update(data);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessTouched(data.Id);
		}

		private async Task<(Data.WorkflowProcess data, IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps, List<Data.WorkflowProcessStep> stepData)> PersistFlow(WorkflowProcessConfig.WorkflowProcessConfigItem configuration, Guid? datasetId = null)
		{
			DateTime now = DateTime.UtcNow;

			Data.WorkflowProcess data = new Data.WorkflowProcess
			{
				Id = Guid.NewGuid(),
				ProcessId = configuration.Id,
				Status = Common.Enum.WorkflowProcessStatus.InProgress,
				UserId = await this._authorizationContentResolver.CurrentUserId(),
				DatasetId = datasetId,
				CreatedAt = now,
				UpdatedAt = now,
			};
			this._dbContext.Add(data);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessTouched(data.Id);

			IOrderedEnumerable<WorkflowProcessConfig.WorkflowProcessConfigItem.WorkflowProcessConfigItemStep> steps = configuration.Steps.OrderBy(x => x.Order);
			List<Data.WorkflowProcessStep> stepData = steps.Select(x => new Data.WorkflowProcessStep
			{
				Id = Guid.NewGuid(),
				StepId = x.Id,
				ProcessId = data.Id,
				Status = Common.Enum.WorkflowProcessStatus.Pending,
				WorkflowTaskInstanceDetails = "",
				CreatedAt = now,
				UpdatedAt = now,
			}).ToList();
			this._dbContext.AddRange(stepData);
			await this._dbContext.SaveChangesAsync();
			this._eventBroker.EmitWorkflowProcessStepTouched(stepData.Select(x => x.Id));
			return (data, steps, stepData);
		}

		private async Task ExecuteOnboarding(DatasetPersist model, Guid id, Guid processId, Guid stepId, string identifyingTag, Guid? datasetId = null)
		{
			this._logger.Debug(new MapLogEntry("execute-onboarding").And("model", model).And("processId", processId).And("stepId", stepId));
			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>().Kinds(Enum.Parse<Common.WorkflowDefinitionKind>(identifyingTag)).ExcludeStaled(true).CollectAsync();
			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.FirstOrDefault();
			App.Model.WorkflowExecution execution = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = datasetId ?? Guid.NewGuid(),
					name = model.Name,
					description = model.Description,
					headline = model.Headline,
					fields_of_science = model.FieldOfScience,
					languages = model.Language,
					keywords = model.Keywords,
					countries = model.Country,
					publishedUrl = model.Url,
					citeAs = model.CiteAs,
					license = model.License,
					dataLocations = this._jsonHandlingService.ToJsonSafe(model.DataLocations.Select(x => new
					{
						kind = x.Kind,
						location = x.Location,
					})),
					date_published = model.DatePublished,
					userId = await this._authorizationContentResolver.SubjectIdOfCurrentUserAsGuid(),
					doi = model.Doi,
					workflow_process_step_information = new
					{
						id = id,
						process_id = processId,
						step_id = stepId
					}
				}
			}, new FieldSet(nameof(App.Model.WorkflowExecution.Id), nameof(App.Model.WorkflowExecution.WorkflowId)));
		}

		private async Task ExecuteCddIngestion(Guid datasetId, Guid processId, Guid stepId, Guid stepIdentifier, string identifyingTag)
		{
			this._logger.Debug(new MapLogEntry("execute-cdd-ingestion").And("datasetId", datasetId).And("processId", processId).And("stepId", stepId));

			await this._authorizationService.AuthorizeForce(Permission.CddIngestDataset);
			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetCddIngest);

			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>().Kinds(Enum.Parse<Common.WorkflowDefinitionKind>(identifyingTag)).ExcludeStaled(true).CollectAsync();
			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.FirstOrDefault();

			_ = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = datasetId,
					workflow_process_step_information = new
					{
						id = stepId,
						step_id = stepIdentifier,
						process_id = processId
					},
				}
			}, new FieldSet
			{
				Fields = [nameof(App.Model.WorkflowExecution.Id), nameof(App.Model.WorkflowExecution.WorkflowId),]
			});
		}

		private async Task ExecuteProfiling(ProfilingModel profilingModel, Guid processId, Guid stepId, Guid stepIdentifier, string identifyingTag)
		{
			this._logger.Debug(new MapLogEntry("execute-profiling").And("profilingModel", profilingModel).And("processId", processId).And("stepId", stepId));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetProfiling);

			IFieldSet fields = new FieldSet(
				nameof(App.Model.Dataset.Id),
				nameof(App.Model.Dataset.Name),
				nameof(App.Model.Dataset.Description),
				nameof(App.Model.Dataset.Headline),
				nameof(App.Model.Dataset.FieldOfScience),
				nameof(App.Model.Dataset.Language),
				nameof(App.Model.Dataset.Keywords),
				nameof(App.Model.Dataset.Country),
				nameof(App.Model.Dataset.Url),
				nameof(App.Model.Dataset.Doi),
				nameof(App.Model.Dataset.DatePublished),
				nameof(App.Model.Dataset.CiteAs),
				nameof(App.Model.Dataset.License),
				nameof(App.Model.Dataset.ArchivedAt),
				nameof(App.Model.Dataset.Status),
				nameof(App.Model.Dataset.UploadedBy));
			List<DataManagement.Model.Dataset> datas = (await this._queryFactory.Query<DatasetHttpQuery>().Ids(profilingModel.DatasetId).CollectAsync(fields))?.Items ?? [];
			if (datas == null || datas.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", profilingModel.DatasetId, nameof(App.Model.Dataset)]);
			if (datas.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", profilingModel.DatasetId, nameof(App.Model.Dataset)]);
			App.Model.Dataset model = await this._builderFactory.Builder<App.Model.Builder.DatasetBuilder>().Build(fields, datas.First());

			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>()
				.Kinds(Common.WorkflowDefinitionKind.DatasetProfiling)
				.ExcludeStaled(true)
				.CollectAsync();

			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.FirstOrDefault();
			_ = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = model.Id,
					name = model.Name,
					description = model.Description,
					headline = model.Headline,
					fields_of_science = model.FieldOfScience,
					languages = model.Language,
					keywords = model.Keywords,
					countries = model.Country,
					url = model.Url,
					doi = model.Doi,
					date_published = model.DatePublished,
					citeAs = model.CiteAs,
					license = model.License,
					dataset_file_path = await this._storageService.DirectoryOf(Common.StorageType.Dataset, model.Id.ToString()),
					userId = model.UploadedBy,
					data_store_kind = profilingModel.Kind,
					archivedAt = model.ArchivedAt,
					database_name = profilingModel.DatabaseName,
					workflow_process_step_information = new
					{
						id = stepId,
						step_id = stepIdentifier,
						process_id = processId,
					},
				}
			}, new FieldSet
			{
				Fields = [
				nameof(App.Model.WorkflowExecution.Id),
				nameof(App.Model.WorkflowExecution.WorkflowId),
				]
			});
		}

		private async Task ExecuteLinkingReport(Guid datasetId, Guid processId, Guid stepId, Guid stepIdentifier, string identifyingTag)
		{
			this._logger.Debug(new MapLogEntry("execute-linking-report").And("processId", processId).And("stepId", stepId));
			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetLinkingReport);
			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>().Kinds(Enum.Parse<Common.WorkflowDefinitionKind>(identifyingTag)).ExcludeStaled(true).CollectAsync();
			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.FirstOrDefault();
			_ = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = datasetId,
					workflow_process_step_information = new
					{
						id = stepId,
						step_id = stepIdentifier,
						process_id = processId,
					},
				}
			}, new FieldSet
			{
				Fields = [nameof(App.Model.WorkflowExecution.Id), nameof(App.Model.WorkflowExecution.WorkflowId),]
			});
		}

		private async Task ExecutePackaging(Guid datasetId, Guid processId, Guid stepId, Guid stepIdentifier, string identifyingTag)
		{
			this._logger.Debug(new MapLogEntry("execute-packaging").And("datasetId", datasetId).And("processId", processId).And("stepId", stepId));

			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetPackaging);

			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>().Kinds(Enum.Parse<Common.WorkflowDefinitionKind>(identifyingTag)).ExcludeStaled(true).CollectAsync();
			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.FirstOrDefault();

			_ = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = datasetId,
					workflow_process_step_information = new
					{
						id = stepId,
						step_id = stepIdentifier,
						process_id = processId,
					},
				},
			}, new FieldSet
			{
				Fields = [nameof(App.Model.WorkflowExecution.Id), nameof(App.Model.WorkflowExecution.WorkflowId),]
			});
		}

		private async Task ExecuteRecommendationRegistering(Guid datasetId, Guid processId, Guid stepId, Guid stepIdentifier, string identifyingTag)
		{
			await this._authorizationService.AuthorizeForce(Permission.CanExecuteDatasetRecommendationRegistering);

			List<Airflow.Model.AirflowDag> definitions = await this._queryFactory.Query<WorkflowDefinitionHttpQuery>().Kinds(Enum.Parse<Common.WorkflowDefinitionKind>(identifyingTag)).ExcludeStaled(true).CollectAsync();
			if (definitions == null || definitions.Count == 0) throw new DGNotFoundException(this._localizer["general_notFound", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			if (definitions.Count > 1) throw new DGFoundManyException(this._localizer["general_nonUnique", identifyingTag, nameof(App.Model.WorkflowDefinition)]);
			Airflow.Model.AirflowDag selectedDefinition = definitions.FirstOrDefault();
			_ = await this._airflowService.ExecuteWorkflowAsync(new App.Model.WorkflowExecutionArgs
			{
				WorkflowId = selectedDefinition.Id,
				Configurations = new
				{
					id = datasetId,
					workflow_process_step_information = new
					{
						id = stepId,
						step_id = stepIdentifier,
						process_id = processId,
					},
				}
			}, new FieldSet
			{
				Fields = [
				nameof(App.Model.WorkflowExecution.Id),
				nameof(App.Model.WorkflowExecution.WorkflowId),
				]
			});
		}
	}
}
