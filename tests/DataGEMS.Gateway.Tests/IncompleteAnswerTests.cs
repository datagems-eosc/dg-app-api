using DataGEMS.Gateway.App.Common.Enum;
using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class IncompleteAnswerTests : GatewayTest
	{
		private const int UnderpinningService = 104;
		private const int NotFound = 113;
		private const int IncompatibleResponse = 115;
		private const String Id = "3d0a8a5e-5d0c-4d5c-9c7e-0a7d1c1b2f10";

		public IncompleteAnswerTests(GatewayFixture gateway) : base(gateway) { }

		[Theory]
		[InlineData("{'code':200}")]
		[InlineData("{'code':200,'datasets':null}")]
		[InlineData("{'code':200,'datasets':[]}")]
		public async Task Answer_without_datasets_means_that_there_are_none(String answer)
		{
			TestUser user = new TestUser("dg_admin");
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, HttpStatusCode.OK, answer);

			JToken result = await ReadAsync(await this.PostAsync(user, "/api/dataset/query", new JObject() { ["project"] = Fields("id") }), HttpStatusCode.OK);
			Assert.Empty(result["items"]);
			Assert.Equal(0, (int)result["count"]);

			await ReadErrorAsync(await this.GetAsync(user, $"/api/dataset/{Id}?f=id"), HttpStatusCode.NotFound, NotFound);
		}

		[Fact]
		public async Task Missing_values_of_a_dataset_are_left_out()
		{
			this.Services.AnswerDatasetProfiles(new JObject() { ["nodes"] = new JArray(SimulatedServices.Node(Guid.Parse(Id), new JObject() { ["name"] = "Weather" }, "sc:Dataset")) });

			JToken dataset = await ReadAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/dataset/{Id}?f=id&f=name&f=status&f=datePublished&f=size&f=keywords"), HttpStatusCode.OK);

			Assert.Equal(new String[] { "id", "name" }, ((JObject)dataset).Properties().Select(x => x.Name));
		}

		[Fact]
		public async Task Unreadable_dataset_does_not_hide_the_others()
		{
			JObject withoutId = SimulatedServices.Dataset(Guid.NewGuid(), "Without id");
			withoutId["nodes"][0]["id"] = null;
			JObject withUnreadableSize = SimulatedServices.Dataset(Guid.NewGuid(), "Unreadable size");
			withUnreadableSize["nodes"][0]["properties"]["size"] = "big";
			this.Services.AnswerDatasetProfiles(withoutId, withUnreadableSize, SimulatedServices.Dataset(Guid.Parse(Id), "Weather"));

			JToken result = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", new JObject() { ["project"] = Fields("name") }), HttpStatusCode.OK);

			Assert.Equal("Weather", (String)Assert.Single(result["items"])["name"]);
		}

		[Fact]
		public async Task Failure_inside_a_successful_answer_is_reported()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, HttpStatusCode.OK, "{\"code\":500,\"message\":\"internal details\"}");

			JToken error = await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", new JObject() { ["project"] = Fields("id") }), HttpStatusCode.FailedDependency, UnderpinningService);

			Assert.DoesNotContain("internal details", error.ToString());
		}

		[Theory]
		[InlineData("null")]
		[InlineData("[]")]
		[InlineData("\"text\"")]
		public async Task Answer_of_another_form_is_reported(String answer)
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, HttpStatusCode.OK, answer);

			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", new JObject() { ["project"] = Fields("id") }), HttpStatusCode.BadGateway, IncompatibleResponse);
		}

		[Theory]
		[InlineData("search/disambiguate-intent", "{'query':'rain'}", "https://intent-disambiguation.invalid/api/v1/intent", "{'intent':'unknown'}")]
		[InlineData("search/package/recommend", $"{{'packagesCount':1,'datasetsPerPackage':1,'datasetIds':['{Id}'],'project':{{'fields':['name']}}}}", "https://dataset-packaging.invalid/recommend/", "{'packages':[{'name':'Climate','datasets':['not an id']}]}")]
		public async Task Unknown_value_in_an_answer_is_reported(String url, String body, String service, String answer)
		{
			this.Services.Answer(HttpMethod.Post, service, HttpStatusCode.OK, answer);

			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), $"/api/{url}", JObject.Parse(body)), HttpStatusCode.BadGateway, IncompatibleResponse);
		}

		[Theory]
		[InlineData("search/cross-dataset", "{'query':'rain','project':{'fields':['hits.content']}}", $"{SimulatedServices.DataModelManagement}/cross-dataset-discovery/search", "result", "{}", "{'content':{'metadata':{}}}", "{'content':{'metadata':{'results':null}}}", "{'content':{'metadata':{'results':[]}}}")]
		[InlineData("search/recommend", "{'query':'rain','project':{'fields':['query']}}", "https://query-recommender.invalid/api/v1/recommend-next-queries", "result", "{}", "{'next_queries':null}", "{'next_queries':[]}")]
		[InlineData("search/disambiguate-query", $"{{'query':'rain','datasetIds':['{Id}'],'project':{{'fields':['results']}}}}", $"{SimulatedServices.DataModelManagement}/query-disambiguation", "result.results", "{'ap':{'nodes':[],'edges':[]}}")]
		[InlineData("search/package/recommend", $"{{'packagesCount':1,'datasetsPerPackage':1,'datasetIds':['{Id}'],'project':{{'fields':['name']}}}}", "https://dataset-packaging.invalid/recommend/", "packages", "{'packages':[]}")]
		public async Task Search_that_finds_nothing_returns_an_empty_list(String url, String body, String service, String list, params String[] answers)
		{
			foreach (String answer in answers)
			{
				this.Services.Answer(HttpMethod.Post, service, HttpStatusCode.OK, answer);

				JToken response = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), $"/api/{url}", JObject.Parse(body)), HttpStatusCode.OK);

				Assert.Empty(response.SelectToken(list, true));
			}
		}

		[Fact]
		public async Task Dataset_without_recommendations_returns_an_empty_list()
		{
			foreach (String answer in new String[] { "{}", "{'content':null}", "{'content':{'ap':{'nodes':[],'edges':[]}}}" })
			{
				this.Services.Answer(HttpMethod.Post, $"{SimulatedServices.DataModelManagement}/dataset-recsys/recommend", HttpStatusCode.OK, answer);

				Assert.Empty(await ReadAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/search/dataset/{Id}/recommend?f=name"), HttpStatusCode.OK));
			}
			Assert.DoesNotContain(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch);
		}

		[Fact]
		public async Task Failed_query_in_a_dataset_is_reported_in_the_result()
		{
			this.Services.Answer(HttpMethod.Get, "https://in-data-exploration.invalid/explore", HttpStatusCode.OK, "{\"question\":\"rain\",\"sql_query\":\"SELECT city\",\"sql_results\":{\"status\":\"error\",\"message\":\"no such table\",\"data\":null}}");
			JObject lookup = new JObject() { ["query"] = "rain", ["datasetIds"] = new JArray(Id), ["project"] = Fields("status") };

			JToken response = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/search/in-data-explore", lookup), HttpStatusCode.OK);

			Assert.Equal("Error", (String)response["result"]["statusName"]);
		}

		[Fact]
		public async Task Workflow_that_airflow_does_not_know_is_not_started()
		{
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerWorkflows();
			this.Services.Answer(HttpMethod.Get, SimulatedServices.Airflow, HttpStatusCode.OK, "{\"dags\":[]}");

			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/workflow-process/package?f=id", new JObject() { ["id"] = datasetId }), HttpStatusCode.NotFound, NotFound);

			Assert.Empty(this.Services.StartedWorkflows());
			Assert.False(await this.InDatabaseAsync(db => db.WorkflowProcesses.AnyAsync(x => x.DatasetId == datasetId && x.Status == WorkflowProcessStatus.InProgress)));
		}

		[Fact]
		public async Task Unknown_state_of_a_workflow_is_left_out()
		{
			this.Services.AnswerWorkflows();
			this.Services.Answer(HttpMethod.Post, $"{SimulatedServices.Airflow}/~/dagRuns/list", HttpStatusCode.OK, "{\"dag_runs\":[{\"dag_run_id\":\"run\",\"state\":\"unknown\",\"run_type\":\"unknown\"}]}");
			JObject lookup = new JObject() { ["page"] = new JObject() { ["offset"] = 0, ["size"] = 10 }, ["order"] = new JObject() { ["items"] = new JArray("-start") }, ["project"] = Fields("id", "state", "runType") };

			JToken executions = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/workflow/execution/query", lookup), HttpStatusCode.OK);

			Assert.Equal(new String[] { "id" }, ((JObject)Assert.Single(executions["items"])).Properties().Select(x => x.Name));
		}

		[Fact]
		public async Task Empty_profile_is_returned_without_values()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.UserProfilerMe, HttpStatusCode.OK, "{\"affiliation\":null,\"location\":null,\"orcid\":null}");

			Assert.Empty(await ReadAsync(await this.GetAsync(new TestUser("dg_user"), "/api/user/profile/me?f=affiliation&f=location.city&f=orcid.id"), HttpStatusCode.OK));
		}
	}
}
