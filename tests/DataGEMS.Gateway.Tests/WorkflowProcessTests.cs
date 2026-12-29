using DataGEMS.Gateway.App.Common.Enum;
using DataGEMS.Gateway.App.Data;
using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class WorkflowProcessTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const int UnderpinningService = 104;
		private const int NotFound = 113;
		private const int ProcessConflict = 116;
		private const String Url = "/api/workflow-process";
		private static readonly String[] OnboardingSteps = ["DatasetOnboarding", "DatasetProfiling", "DatasetLinkingReport", "DatasetPackaging", "DatasetRecommendationRegistering", "CDD_Ingest"];
		private static readonly String[] MetadataUpdateSteps = ["DatasetDmmMetadataUpdate", "DatasetCddMetadataUpdate", "DatasetPackagingMetadataUpdate", "DatasetRecommenderMetadataUpdate", "DatasetLinkingMetadataUpdate"];

		public WorkflowProcessTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Onboarding_runs_all_its_steps_in_order()
		{
			this.Services.AnswerWorkflows();
			TestUser uploader = new TestUser("dg_dataset-uploader");
			TestUser airflow = new TestUser("dg_system");

			await ReadAsync(await this.PostAsync(uploader, $"{Url}/onboard?f=id", Onboarding()), HttpStatusCode.OK);
			(String kind, JToken values) = Assert.Single(this.Services.StartedWorkflows());
			Assert.Equal(OnboardingSteps[0], kind);
			Assert.Equal("Weather", (String)values["name"]);
			Assert.Equal(uploader.Subject, (String)values["userId"]);
			Guid datasetId = (Guid)values["id"];
			this.Services.AnswerDatasets((datasetId, "Weather"));
			await ReadAsync(await this.GetAsync(uploader, $"/api/dataset/{datasetId}?f=id"), HttpStatusCode.OK);

			JObject onboarded = new JObject() { ["workflowProcessStep"] = this.LastStep(), ["profiling"] = new JObject() { ["id"] = datasetId, ["dataStoreKind"] = 0 } };
			await ReadAsync(await this.PostAsync(airflow, $"{Url}/step/finalize-onboarding", onboarded), HttpStatusCode.OK);
			foreach (String step in new String[] { "profiling", "linking-report", "packaging", "recommendation", "cdd-ingestion" })
			{
				Assert.Equal(WorkflowProcessStatus.InProgress, (await this.ProcessAsync(datasetId)).Status);
				await ReadAsync(await this.PostAsync(airflow, $"{Url}/step/finalize-{step}", Finished(this.LastStep(), datasetId)), HttpStatusCode.OK);
			}

			Assert.Equal(OnboardingSteps, this.Services.StartedWorkflows().Select(x => x.Kind));
			WorkflowProcess process = await this.ProcessAsync(datasetId);
			Assert.Equal(WorkflowProcessStatus.Succeeded, process.Status);
			Assert.All(await this.StepsAsync(process.Id), x => Assert.Equal(WorkflowProcessStatus.Succeeded, x.Status));
		}

		[Theory]
		[InlineData("profile", "DatasetProfiling", "profiling")]
		[InlineData("linking_report", "DatasetLinkingReport", "linking-report")]
		[InlineData("package", "DatasetPackaging", "packaging")]
		[InlineData("recommendation-register", "DatasetRecommendationRegistering", "recommendation")]
		[InlineData("cdd-ingest", "CDD_Ingest", "cdd-ingestion")]
		public async Task Single_step_ends_its_process_without_starting_another(String url, String kind, String step)
		{
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerWorkflows();
			this.Services.AnswerDatasets((datasetId, "Weather"));

			JToken started = await ReadAsync(await this.PostAsync(new TestUser("dg_dataset-curator"), $"{Url}/{url}?f=id", new JObject() { ["id"] = datasetId, ["dataStoreKind"] = 0 }), HttpStatusCode.OK);
			Assert.Equal(datasetId, (Guid)Assert.Single(this.Services.StartedWorkflows()).Values["id"]);
			await ReadAsync(await this.PostAsync(new TestUser("dg_system"), $"{Url}/step/finalize-{step}", Finished(this.LastStep(), datasetId)), HttpStatusCode.OK);

			Assert.Equal(new String[] { kind }, this.Services.StartedWorkflows().Select(x => x.Kind));
			Assert.Equal(WorkflowProcessStatus.Succeeded, await this.StatusAsync((Guid)started["id"]));
		}

		[Fact]
		public async Task Process_that_cannot_be_started_is_reported_and_does_not_stay_in_progress()
		{
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerWorkflows();
			this.Services.Answer(HttpMethod.Post, $"{SimulatedServices.Airflow}/DatasetPackaging/dagRuns", HttpStatusCode.InternalServerError, "internal details");

			JToken error = await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), $"{Url}/package?f=id", new JObject() { ["id"] = datasetId }), HttpStatusCode.FailedDependency, UnderpinningService);

			Assert.DoesNotContain("internal details", error.ToString());
			Assert.False(await this.InDatabaseAsync(db => db.WorkflowProcesses.AnyAsync(x => x.DatasetId == datasetId && x.Status == WorkflowProcessStatus.InProgress)));
		}

		[Fact]
		public async Task Failed_step_fails_the_process()
		{
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerWorkflows();
			await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), $"{Url}/package?f=id", new JObject() { ["id"] = datasetId }), HttpStatusCode.OK);

			await ReadAsync(await this.PostAsync(new TestUser("dg_system"), $"{Url}/step/persist", this.LastStep(WorkflowProcessStatus.Failed)), HttpStatusCode.OK);

			Assert.Equal(WorkflowProcessStatus.Failed, (await this.ProcessAsync(datasetId)).Status);
		}

		[Fact]
		public async Task Metadata_update_runs_all_its_steps_with_the_values_that_were_reported()
		{
			Guid datasetId = Guid.NewGuid();
			await this.StartMetadataUpdateAsync(this.Editor(datasetId), datasetId);
			Assert.Equal("New name", (String)Assert.Single(this.Services.StartedWorkflows()).Values["name"]);

			for (int i = 0; i < MetadataUpdateSteps.Length; i++)
			{
				Assert.Equal(MetadataUpdateSteps[i], this.Services.StartedWorkflows().Last().Kind);
				Assert.Equal(WorkflowProcessStatus.InProgress, (await this.ProcessAsync(datasetId)).Status);
				await this.ReportMetadataUpdateAsync(this.LastStep(), datasetId, "Reported name");
			}

			Assert.Equal(MetadataUpdateSteps, this.Services.StartedWorkflows().Select(x => x.Kind));
			Assert.All(this.Services.StartedWorkflows().Skip(1), x => Assert.Equal("Reported name", (String)x.Values["name"]));
			Assert.Equal(WorkflowProcessStatus.Succeeded, (await this.ProcessAsync(datasetId)).Status);
		}

		[Fact]
		public async Task Repeated_callback_does_not_start_a_step_again()
		{
			Guid datasetId = Guid.NewGuid();
			await this.StartMetadataUpdateAsync(this.Editor(datasetId), datasetId);
			JObject first = this.LastStep();

			await this.ReportMetadataUpdateAsync(first, datasetId);
			await this.ReportMetadataUpdateAsync(first, datasetId);

			Assert.Equal(MetadataUpdateSteps.Take(2), this.Services.StartedWorkflows().Select(x => x.Kind));
		}

		[Fact]
		public async Task Callback_after_a_failure_does_not_continue_the_update()
		{
			Guid datasetId = Guid.NewGuid();
			await this.StartMetadataUpdateAsync(this.Editor(datasetId), datasetId);
			await this.ReportMetadataUpdateAsync(this.LastStep(WorkflowProcessStatus.Failed), datasetId);
			Assert.Equal(WorkflowProcessStatus.Failed, (await this.ProcessAsync(datasetId)).Status);

			await this.ReportMetadataUpdateAsync(this.LastStep(), datasetId);

			Assert.Single(this.Services.StartedWorkflows());
			Assert.Equal(WorkflowProcessStatus.Failed, (await this.ProcessAsync(datasetId)).Status);
		}

		[Fact]
		public async Task Metadata_update_fails_when_its_next_step_cannot_be_started()
		{
			Guid datasetId = Guid.NewGuid();
			await this.StartMetadataUpdateAsync(this.Editor(datasetId), datasetId);
			this.Services.Answer(HttpMethod.Post, $"{SimulatedServices.Airflow}/{MetadataUpdateSteps[1]}/dagRuns", HttpStatusCode.InternalServerError, "internal details");

			await this.ReportMetadataUpdateAsync(this.LastStep(), datasetId);

			WorkflowProcess process = await this.ProcessAsync(datasetId);
			Assert.Equal(WorkflowProcessStatus.Failed, process.Status);
			Assert.Single(await this.StepsAsync(process.Id), x => x.Status == WorkflowProcessStatus.Succeeded);
		}

		[Fact]
		public async Task Callback_for_another_dataset_is_refused()
		{
			Guid datasetId = Guid.NewGuid();
			await this.StartMetadataUpdateAsync(this.Editor(datasetId), datasetId);
			JObject body = Finished(this.LastStep(), Guid.NewGuid());
			body["metadata"] = Metadata("Reported name");

			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_system"), $"{Url}/step/finalize-metadata-update", body), HttpStatusCode.NotFound, NotFound);

			Assert.Single(this.Services.StartedWorkflows());
		}

		[Fact]
		public async Task Metadata_update_is_refused_while_another_process_runs()
		{
			Guid datasetId = Guid.NewGuid();
			TestUser user = this.Editor(datasetId);
			await this.StartMetadataUpdateAsync(user, datasetId);

			await ReadErrorAsync(await this.PostAsync(user, $"{Url}/update-metadata?f=id", MetadataUpdate(datasetId)), HttpStatusCode.Conflict, ProcessConflict);

			Assert.Single(this.Services.StartedWorkflows());
		}

		[Fact]
		public async Task Metadata_update_is_refused_when_the_dataset_is_not_ready()
		{
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerWorkflows();
			this.Services.AnswerDatasetProfiles(SimulatedServices.Dataset(datasetId, "Weather", "staged"));

			await ReadErrorAsync(await this.PostAsync(this.Editor(datasetId), $"{Url}/update-metadata?f=id", MetadataUpdate(datasetId)), HttpStatusCode.Conflict, ProcessConflict);

			Assert.Empty(this.Services.StartedWorkflows());
		}

		[Fact]
		public async Task Metadata_update_needs_a_grant_to_edit_the_same_dataset()
		{
			Guid datasetId = Guid.NewGuid();
			TestUser user = this.Editor(Guid.NewGuid());
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");

			await ReadErrorAsync(await this.PostAsync(user, $"{Url}/update-metadata?f=id", MetadataUpdate(datasetId)), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Configuration_lists_the_processes()
		{
			JToken configuration = await ReadAsync(await this.GetAsync(new TestUser("dg_admin"), $"{Url}/config"), HttpStatusCode.OK);

			Assert.Equal(OnboardingSteps, configuration["items"].First(x => (int)x["kind"] == 0)["steps"].OrderBy(x => (int)x["order"]).Select(x => (String)x["taskId"]));
		}

		[Fact]
		public async Task Queries_return_the_total_only_when_it_is_asked_for()
		{
			TestUser admin = new TestUser("dg_admin");
			Guid datasetId = Guid.NewGuid();
			List<Guid> processIds = await this.AddProcessesAsync(datasetId, 3);
			JObject processes = new JObject() { ["datasetIds"] = new JArray(datasetId) };
			JObject steps = new JObject() { ["processIds"] = new JArray(processIds) };

			foreach ((String url, JObject lookup) in new (String, JObject)[] { ($"{Url}/query", processes), ($"{Url}/step/query", steps) })
			{
				foreach ((int offset, bool? countAll, int items, int count) in new (int, bool?, int, int)[] { (0, true, 2, 3), (2, true, 1, 3), (3, true, 0, 3), (0, false, 2, 2), (0, null, 2, 2) })
				{
					lookup["page"] = new JObject() { ["offset"] = offset, ["size"] = 2 };
					lookup["order"] = new JObject() { ["items"] = new JArray("-createdAt") };
					lookup["metadata"] = countAll == null ? null : new JObject() { ["countAll"] = countAll };
					lookup["project"] = Fields("id");

					JToken result = await ReadAsync(await this.PostAsync(admin, url, lookup), HttpStatusCode.OK);

					Assert.Equal(items, result["items"].Count());
					Assert.Equal(count, (int)result["count"]);
				}
			}
		}

		private TestUser Editor(Guid datasetId)
		{
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-edit");
			return user;
		}

		//finished processes of the dataset, each with one step
		private Task<List<Guid>> AddProcessesAsync(Guid datasetId, int number)
		{
			return this.InDatabaseAsync(async db =>
			{
				List<WorkflowProcess> processes = Enumerable.Range(0, number).Select(x => DateTime.UtcNow.AddSeconds(x)).Select(x => new WorkflowProcess() { Id = Guid.NewGuid(), ProcessId = Guid.NewGuid(), DatasetId = datasetId, Status = WorkflowProcessStatus.Succeeded, CreatedAt = x, UpdatedAt = x }).ToList();
				db.WorkflowProcesses.AddRange(processes);
				db.WorkflowProcessSteps.AddRange(processes.Select(x => new WorkflowProcessStep() { Id = Guid.NewGuid(), ProcessId = x.Id, StepId = Guid.NewGuid(), Status = x.Status, CreatedAt = x.CreatedAt, UpdatedAt = x.UpdatedAt }));
				await db.SaveChangesAsync();
				return processes.Select(x => x.Id).ToList();
			});
		}

		private async Task StartMetadataUpdateAsync(TestUser user, Guid datasetId)
		{
			this.Services.AnswerWorkflows();
			this.Services.AnswerDatasets((datasetId, "Weather"));
			await ReadAsync(await this.PostAsync(user, $"{Url}/update-metadata?f=id", MetadataUpdate(datasetId)), HttpStatusCode.OK);
		}

		private async Task ReportMetadataUpdateAsync(JObject step, Guid datasetId, String name = "New name")
		{
			JObject body = Finished(step, datasetId);
			body["metadata"] = Metadata(name);
			await ReadAsync(await this.PostAsync(new TestUser("dg_system"), $"{Url}/step/finalize-metadata-update", body), HttpStatusCode.OK);
		}

		//what the last started workflow reports back about its step
		private JObject LastStep(WorkflowProcessStatus status = WorkflowProcessStatus.Succeeded)
		{
			JToken step = this.Services.StartedWorkflows().Last().Values["workflow_process_step_information"];
			return new JObject() { ["id"] = step["id"], ["processId"] = step["process_id"], ["stepId"] = step["step_id"], ["status"] = (short)status, ["workflowTaskInstanceDetails"] = "details" };
		}

		private Task<WorkflowProcess> ProcessAsync(Guid datasetId)
		{
			return this.InDatabaseAsync(db => db.WorkflowProcesses.SingleAsync(x => x.DatasetId == datasetId));
		}

		private Task<WorkflowProcessStatus> StatusAsync(Guid processId)
		{
			return this.InDatabaseAsync(db => db.WorkflowProcesses.Where(x => x.Id == processId).Select(x => x.Status).SingleAsync());
		}

		private Task<List<WorkflowProcessStep>> StepsAsync(Guid processId)
		{
			return this.InDatabaseAsync(db => db.WorkflowProcessSteps.Where(x => x.ProcessId == processId).ToListAsync());
		}

		private static JObject Finished(JObject step, Guid datasetId)
		{
			return new JObject() { ["workflowProcessStep"] = step, ["datasetId"] = datasetId };
		}

		private static JObject Metadata(String name)
		{
			return new JObject()
			{
				["name"] = name,
				["headline"] = "Weather",
				["description"] = "Weather",
				["license"] = "MIT",
				["keywords"] = new JArray("rain"),
				["fieldOfScience"] = new JArray("OTHER"),
				["country"] = new JArray("GR")
			};
		}

		private static JObject MetadataUpdate(Guid datasetId)
		{
			JObject model = Metadata("New name");
			model["id"] = datasetId;
			return model;
		}

		private static JObject Onboarding()
		{
			JObject model = Metadata("Weather");
			model["datePublished"] = "2026-01-01";
			model["dataLocations"] = new JArray(new JObject() { ["kind"] = 1, ["location"] = "https://data.invalid/weather.csv" });
			return model;
		}
	}
}
