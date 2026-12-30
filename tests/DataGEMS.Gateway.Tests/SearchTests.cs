using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class SearchTests : GatewayTest
	{
		private static readonly String CrossDataset = TestConfiguration.Resolve(SimulatedServices.CrossDatasetSearchTemplate);
		private static readonly String Intent = TestConfiguration.Resolve(SimulatedServices.IntentTemplate);
		private static readonly String QueryDisambiguation = TestConfiguration.Resolve(SimulatedServices.QueryDisambiguationTemplate);
		private static readonly String Keywords = $"{SimulatedServices.DataModelManagement}/generic-document/keyword-search";
		private static readonly String KeywordsPattern = TestConfiguration.Resolve("%{APGeneratorBaseUrl}%api/v1/generic-document/keyword-search");
		private static readonly String Packages = TestConfiguration.Resolve(SimulatedServices.PackageRecommendationTemplate);

		public SearchTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Cross_dataset_search_leaves_out_the_datasets_that_the_user_cannot_see()
		{
			Guid visible = Guid.NewGuid();
			Guid hidden = Guid.NewGuid();
			JArray hits = new JArray(Hit(hidden, "hidden text", 0.9), Hit(visible, "visible text", 0.8));
			this.Services.Answer(HttpMethod.Post, CrossDataset, x => SimulatedServices.Json(new JObject() { ["content"] = new JObject() { ["metadata"] = new JObject() { ["results"] = hits } } }));
			this.Services.AnswerDatasets((visible, "Weather"));
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, visible, "dg_ds-browse");

			//without the fields of the dataset the results must be left out too
			foreach (JObject fields in new JObject[] { Fields("dataset.id", "hits.content"), Fields("hits.content") })
			{
				JToken response = await ReadAsync(await this.PostAsync(user, "/api/search/cross-dataset", new JObject() { ["query"] = "rain", ["project"] = fields }), HttpStatusCode.OK);

				Assert.Equal("visible text", (String)Assert.Single(Assert.Single(response["result"])["hits"])["content"]);
				Assert.DoesNotContain("hidden text", response.ToString());
			}
		}

		[Fact]
		public async Task In_data_search_returns_the_rows_that_were_found()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.InDataExploration, HttpStatusCode.OK, "{\"question\":\"rain\",\"sql_query\":\"SELECT city\",\"sql_results\":{\"status\":\"success\",\"message\":\"done\",\"data\":[{\"city\":\"Athens\"}]}}");
			TestUser user = new TestUser("dg_user");
			JObject lookup = new JObject() { ["query"] = "rain", ["datasetIds"] = new JArray(Guid.NewGuid()), ["project"] = Fields("status", "entries") };

			JToken response = await ReadAsync(await this.PostAsync(user, "/api/search/in-data-explore", lookup), HttpStatusCode.OK);

			Assert.Contains("Athens", response["result"]["entries"].ToString());
			Assert.Contains("SELECT city", response["result"]["entries"].ToString());
		}

		[Fact]
		public async Task Intent_needs_access_to_every_dataset_of_the_request()
		{
			this.Services.Answer(HttpMethod.Post, Intent, HttpStatusCode.OK, "{\"intent\":\"dataset_search\",\"confidence\":0.9,\"search_query\":\"rain\"}");
			Guid granted = Guid.NewGuid();
			TestUser user = new TestUser();
			this.Keycloak.GrantDataset(user, granted, "dg_ds-browse");

			JToken response = await ReadAsync(await this.PostAsync(user, "/api/search/disambiguate-intent?f=searchQuery", IntentOf(granted)), HttpStatusCode.OK);
			Assert.Equal("rain", (String)response["result"]["searchQuery"]);
			this.Services.Requests.Clear();

			await ReadErrorAsync(await this.PostAsync(user, "/api/search/disambiguate-intent?f=searchQuery", IntentOf(granted, Guid.NewGuid())), HttpStatusCode.Forbidden, Forbidden);
			Assert.DoesNotContain(this.Services.Requests, x => x.Url == Intent);
		}

		[Fact]
		public async Task Query_disambiguation_needs_access_to_every_dataset_of_the_request()
		{
			this.Services.Answer(HttpMethod.Post, QueryDisambiguation, x => SimulatedServices.Json(new JObject()
			{
				["ap"] = new JObject() { ["nodes"] = new JArray(SimulatedServices.Node(Guid.NewGuid(), new JObject() { ["suggested_query"] = "rain in spring" }, "ResultType")), ["edges"] = new JArray() }
			}));
			Guid granted = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, granted, "dg_ds-browse");

			JToken response = await ReadAsync(await this.PostAsync(user, "/api/search/disambiguate-query", Lookup("results", granted)), HttpStatusCode.OK);
			Assert.Equal("rain in spring", (String)Assert.Single(response["result"]["results"]));
			this.Services.Requests.Clear();

			await ReadErrorAsync(await this.PostAsync(user, "/api/search/disambiguate-query", Lookup("results", granted, Guid.NewGuid())), HttpStatusCode.Forbidden, Forbidden);
			Assert.DoesNotContain(this.Services.Requests, x => x.Url == QueryDisambiguation);
		}

		[Fact]
		public async Task Keyword_search_in_documents_needs_a_grant_for_power_search()
		{
			Guid fileId = Guid.NewGuid();
			this.Services.Answer(HttpMethod.Post, KeywordsPattern, HttpStatusCode.OK, "{\"nodes\":[],\"edges\":[]}");
			this.Services.Answer(HttpMethod.Post, Keywords, x => SimulatedServices.Json(new JObject() { ["files"] = new JArray(new JObject() { ["fileObjectId"] = fileId, ["keywords"] = new JArray(new JObject() { ["keyword"] = "rain", ["score"] = 0.5 }) }) }));
			Guid granted = Guid.NewGuid();
			Guid browsable = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, granted, "dg_ds-power-search");
			this.Keycloak.GrantDataset(user, browsable, "dg_ds-browse", "dg_ds-search");

			JToken response = await ReadAsync(await this.PostAsync(user, "/api/search/document/keywords", KeywordsOf(granted, fileId)), HttpStatusCode.OK);
			Assert.Equal("rain", (String)response["result"]["files"][0]["keywords"][0]["keyword"]);
			this.Services.Requests.Clear();

			await ReadErrorAsync(await this.PostAsync(user, "/api/search/document/keywords", KeywordsOf(browsable, fileId)), HttpStatusCode.Forbidden, Forbidden);
			Assert.DoesNotContain(this.Services.Requests, x => x.Url == KeywordsPattern || x.Url == Keywords);
		}

		[Fact]
		public async Task Failing_pattern_service_is_named_in_the_error_of_a_keyword_search()
		{
			this.Services.Answer(HttpMethod.Post, KeywordsPattern, HttpStatusCode.InternalServerError, "internal details");
			Guid granted = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, granted, "dg_ds-power-search");

			JToken error = await ReadErrorAsync(await this.PostAsync(user, "/api/search/document/keywords", KeywordsOf(granted, Guid.NewGuid())), HttpStatusCode.FailedDependency, UnderpinningService);

			Assert.Equal("ap-management", (String)Assert.Single(error["causes"])["source"]);
		}

		[Fact]
		public async Task Recommended_datasets_keep_their_order_and_leave_out_the_ones_that_the_user_cannot_see()
		{
			Guid seed = Guid.NewGuid();
			Guid first = Guid.NewGuid();
			Guid second = Guid.NewGuid();
			Guid hidden = Guid.NewGuid();
			Guid operation = Guid.NewGuid();
			JObject pattern = new JObject()
			{
				["nodes"] = new JArray(new Guid[] { seed, second, hidden, first }.Select(x => SimulatedServices.Node(x, new JObject(), "sc:Dataset"))),
				["edges"] = new JArray(Output(operation, second, 3), Output(operation, hidden, 2), Output(operation, first, 1))
			};
			this.Services.Answer(HttpMethod.Post, SimulatedServices.DatasetRecommendation, x => SimulatedServices.Json(new JObject() { ["code"] = 200, ["content"] = new JObject() { ["ap"] = pattern } }));
			this.Services.AnswerDatasets((second, "Rivers"), (first, "Weather"));
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, seed, "dg_ds-browse");

			JToken datasets = await ReadAsync(await this.GetAsync(user, $"/api/search/dataset/{seed}/recommend?n=3&f=name"), HttpStatusCode.OK);
			Assert.Equal(new String[] { "Weather", "Rivers" }, datasets.Select(x => (String)x["name"]));

			await ReadErrorAsync(await this.GetAsync(user, $"/api/search/dataset/{Guid.NewGuid()}/recommend?f=name"), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Recommended_packages_leave_out_the_datasets_that_the_user_cannot_see()
		{
			Guid visible = Guid.NewGuid();
			this.Services.Answer(HttpMethod.Post, Packages, x => SimulatedServices.Json(new JObject() { ["packages"] = new JArray(new JObject() { ["name"] = "Climate", ["datasets"] = new JArray(visible, Guid.NewGuid()) }) }));
			this.Services.AnswerDatasets((visible, "Weather"));
			JObject lookup = new JObject() { ["packagesCount"] = 1, ["datasetsPerPackage"] = 1, ["datasetIds"] = new JArray(visible), ["project"] = Fields("id", "name") };

			JToken response = await ReadAsync(await this.PostAsync(new TestUser("dg_user"), "/api/search/package/recommend", lookup), HttpStatusCode.OK);

			JToken package = Assert.Single(response["packages"]);
			Assert.Equal("Climate", (String)package["name"]);
			Assert.Equal("Weather", (String)Assert.Single(package["datasets"])["name"]);
		}

		[Theory]
		[InlineData("cross-dataset", "hits.content")]
		[InlineData("in-data-explore", "status")]
		[InlineData("recommend", "query")]
		public async Task User_without_the_required_role_cannot_search(String url, String field)
		{
			await ReadErrorAsync(await this.PostAsync(new TestUser(), $"/api/search/{url}", Lookup(field, Guid.NewGuid())), HttpStatusCode.Forbidden, Forbidden);
		}

		[Theory]
		[InlineData("cross-dataset", "hits.content")]
		[InlineData("in-data-explore", "status")]
		[InlineData("disambiguate-query", "results")]
		[InlineData("recommend", "query")]
		public async Task Search_without_a_query_is_invalid(String url, String field)
		{
			JObject lookup = Lookup(field, Guid.NewGuid());
			lookup.Remove("query");

			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), $"/api/search/{url}", lookup), HttpStatusCode.BadRequest, ModelValidation);
		}

		[Theory]
		[InlineData("{}")]
		[InlineData("{'query':null}")]
		[InlineData("{'query':''}")]
		public async Task Intent_without_a_query_is_refused_with_one_error(String body)
		{
			JToken error = await ReadErrorAsync(await this.PostAsync(new TestUser(), "/api/search/disambiguate-intent?f=searchQuery", JObject.Parse(body)), HttpStatusCode.BadRequest, ModelValidation);

			Assert.Equal("Query is required", (String)Assert.Single(error["context"]["errors"])["message"]);
		}

		[Fact]
		public async Task Intent_accepts_a_query_of_1_to_2000_characters()
		{
			this.Services.Answer(HttpMethod.Post, Intent, HttpStatusCode.OK, "{\"intent\":\"dataset_search\",\"confidence\":0.9,\"search_query\":\"rain\"}");
			TestUser user = new TestUser("dg_user");

			await ReadAsync(await this.PostAsync(user, "/api/search/disambiguate-intent?f=searchQuery", new JObject() { ["query"] = "x" }), HttpStatusCode.OK);
			await ReadAsync(await this.PostAsync(user, "/api/search/disambiguate-intent?f=searchQuery", new JObject() { ["query"] = new String('x', 2000) }), HttpStatusCode.OK);

			JToken error = await ReadErrorAsync(await this.PostAsync(user, "/api/search/disambiguate-intent?f=searchQuery", new JObject() { ["query"] = new String('x', 2001) }), HttpStatusCode.BadRequest, ModelValidation);
			Assert.Equal("Query too long", (String)Assert.Single(error["context"]["errors"])["message"]);
		}

		private static JObject Lookup(String field, params Guid[] datasetIds)
		{
			return new JObject() { ["query"] = "rain", ["datasetIds"] = new JArray(datasetIds), ["project"] = Fields(field) };
		}

		private static JObject IntentOf(params Guid[] datasetIds)
		{
			return new JObject() { ["query"] = "rain", ["context"] = new JObject() { ["datasetIds"] = new JArray(datasetIds) } };
		}

		private static JObject KeywordsOf(Guid datasetId, Guid fileId)
		{
			return new JObject() { ["datasetId"] = datasetId, ["fileObjectIds"] = new JArray(fileId), ["candidateKeywords"] = new JArray("rain"), ["topResultsReturned"] = 1 };
		}

		private static JObject Hit(Guid datasetId, String content, double similarity)
		{
			return new JObject() { ["dataset_id"] = datasetId, ["object_id"] = Guid.NewGuid(), ["content"] = content, ["similarity"] = similarity };
		}

		private static JObject Output(Guid from, Guid to, int rank)
		{
			return new JObject() { ["from"] = from, ["to"] = to, ["labels"] = new JArray("output"), ["properties"] = new JObject() { ["rank"] = rank } };
		}
	}
}
