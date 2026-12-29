using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class WorkflowTests : GatewayTest
	{
		private const int UnderpinningService = 104;
		private const String Run = $"{SimulatedServices.Airflow}/DatasetProfiling/dagRuns/run";

		public WorkflowTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Administrator_can_follow_a_workflow_and_start_a_task_again()
		{
			TestUser admin = new TestUser("dg_admin");
			this.Services.AnswerWorkflows();
			this.Services.Answer(HttpMethod.Get, $"{SimulatedServices.Airflow}/DatasetProfiling", HttpStatusCode.OK, "{\"dag_id\":\"DatasetProfiling\",\"dag_display_name\":\"Profiling\",\"tags\":[]}");
			this.Services.Answer(HttpMethod.Get, Run, HttpStatusCode.OK, "{\"dag_run_id\":\"run\",\"dag_id\":\"DatasetProfiling\",\"state\":\"failed\"}");
			this.Services.Answer(HttpMethod.Post, $"{SimulatedServices.Airflow}/~/dagRuns/list", HttpStatusCode.OK, "{\"dag_runs\":[{\"dag_run_id\":\"run\",\"dag_id\":\"DatasetProfiling\",\"state\":\"failed\"}],\"total_entries\":1}");
			this.Services.Answer(HttpMethod.Get, $"{Run}/taskInstances/load", HttpStatusCode.OK, "{\"id\":\"instance\",\"task_id\":\"load\",\"dag_run_id\":\"run\",\"dag_id\":\"DatasetProfiling\",\"state\":\"failed\",\"pool_slots\":1}");
			this.Services.Answer(HttpMethod.Get, $"{Run}/taskInstances/load/logs/1", HttpStatusCode.OK, "{\"content\":[{\"timestamp\":\"2026-01-01T10:00:00Z\",\"event\":\"file not found\"}]}");
			this.Services.Answer(HttpMethod.Post, $"{SimulatedServices.Airflow}/DatasetProfiling/clearTaskInstances", HttpStatusCode.OK, "{\"task_instances\":[{\"id\":\"instance\",\"task_id\":\"load\",\"dag_run_id\":\"run\",\"dag_id\":\"DatasetProfiling\",\"pool_slots\":1}]}");

			JToken definitions = await ReadAsync(await this.PostAsync(admin, "/api/workflow/definition/query", new JObject() { ["kinds"] = new JArray(1), ["project"] = Fields("id") }), HttpStatusCode.OK);
			Assert.Equal("DatasetProfiling", (String)Assert.Single(definitions["items"])["id"]);
			JToken definition = await ReadAsync(await this.GetAsync(admin, "/api/workflow/definition/DatasetProfiling?f=name"), HttpStatusCode.OK);
			Assert.Equal("Profiling", (String)definition["name"]);
			JObject lookup = new JObject() { ["workflowIds"] = new JArray("DatasetProfiling"), ["page"] = new JObject() { ["offset"] = 0, ["size"] = 10 }, ["order"] = new JObject() { ["items"] = new JArray("-start") }, ["project"] = Fields("id") };
			JToken executions = await ReadAsync(await this.PostAsync(admin, "/api/workflow/execution/query", lookup), HttpStatusCode.OK);
			Assert.Equal("run", (String)Assert.Single(executions["items"])["id"]);
			JToken execution = await ReadAsync(await this.GetAsync(admin, "/api/workflow/definition/DatasetProfiling/execution/run?f=id&f=state"), HttpStatusCode.OK);
			Assert.Equal("run", (String)execution["id"]);
			JToken task = await ReadAsync(await this.GetAsync(admin, "/api/workflow/definition/DatasetProfiling/execution/run/task/load?f=id"), HttpStatusCode.OK);
			Assert.Equal("instance", (String)task["id"]);
			JToken logs = await ReadAsync(await this.GetAsync(admin, "/api/workflow/definition/DatasetProfiling/execution/run/taskinstance/load/logs/1?f=event"), HttpStatusCode.OK);
			Assert.Equal("file not found", (String)Assert.Single(logs)["event"]);
			JObject rerun = new JObject() { ["workflowId"] = "DatasetProfiling", ["workflowExecutionId"] = "run", ["taskIds"] = new JArray("load") };
			Assert.Single(await ReadAsync(await this.PostAsync(admin, "/api/workflow/rerun?f=id", rerun), HttpStatusCode.OK));
		}

		[Fact]
		public async Task Failing_airflow_is_reported_in_the_common_error_format()
		{
			this.Services.AnswerWorkflows();
			this.Services.Answer(HttpMethod.Get, SimulatedServices.Airflow, HttpStatusCode.InternalServerError, "internal details");

			JToken error = await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/workflow/definition/query", new JObject() { ["kinds"] = new JArray(1), ["project"] = Fields("id") }), HttpStatusCode.FailedDependency, UnderpinningService);

			Assert.DoesNotContain("internal details", error.ToString());
		}
	}
}
