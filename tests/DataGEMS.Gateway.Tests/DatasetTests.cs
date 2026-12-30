using Cite.Tools.Data.Query;
using DataGEMS.Gateway.App.AccessToken;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.Tests.Setup;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class DatasetTests : GatewayTest
	{
		private const String Recommender = "%{DatasetRecommenderBaseUrl}%dataset/exist";
		private const String Packaging = "%{DatasetPackagingBaseUrl}%datasets/missing/";
		private const String CrossDatasetDiscovery = "%{CrossDatasetDiscoveryBaseUrl}%dataset/status/";

		public DatasetTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task User_with_a_grant_can_read_the_dataset()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, id, "dg_ds-browse");
			this.Services.AnswerDatasets((id, "Weather"));

			JToken dataset = await ReadAsync(await this.GetAsync(user, $"/api/dataset/{id}?f=id&f=name"), HttpStatusCode.OK);

			Assert.Equal(id.ToString(), (String)dataset["id"]);
			Assert.Equal("Weather", (String)dataset["name"]);
		}

		[Fact]
		public async Task Dataset_is_requested_with_the_token_of_the_user_and_a_correlation_id()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, id, "dg_ds-browse");
			this.Services.AnswerDatasets((id, "Weather"));

			await ReadAsync(await this.GetAsync(user, $"/api/dataset/{id}?f=id"), HttpStatusCode.OK);

			SimulatedRequest request = Assert.Single(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch);
			Assert.Contains($"nodeIds={id}", request.Uri.Query);
			Assert.Equal($"Bearer {SimulatedServices.ExchangedToken(user)}", request.Message.Headers.Authorization.ToString());
			Assert.False(String.IsNullOrEmpty(request.Message.Headers.GetValues("x-tracking-correlation").Single()));
		}

		[Fact]
		public async Task Grant_on_one_dataset_gives_no_access_to_another()
		{
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, Guid.NewGuid(), "dg_ds-browse");

			await ReadErrorAsync(await this.GetAsync(user, $"/api/dataset/{Guid.NewGuid()}?f=id"), HttpStatusCode.Forbidden, Forbidden);

			Assert.DoesNotContain(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch);
		}

		[Fact]
		public async Task Administrator_can_read_a_dataset_without_a_grant()
		{
			TestUser admin = new TestUser("dg_admin");
			Guid id = Guid.NewGuid();
			this.Services.AnswerDatasets((id, "Weather"));

			await ReadAsync(await this.GetAsync(admin, $"/api/dataset/{id}?f=id"), HttpStatusCode.OK);
		}

		[Fact]
		public async Task Query_passes_the_filters_on_and_returns_the_total()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, x => SimulatedServices.Json(new JObject()
			{
				["code"] = 200, ["datasets"] = new JArray(SimulatedServices.Dataset(Guid.NewGuid(), "Weather")), ["offset"] = 10, ["count"] = 1, ["total"] = 11
			}));
			JObject lookup = new JObject()
			{
				["like"] = "wea",
				["page"] = new JObject() { ["offset"] = 10, ["size"] = 10 },
				["order"] = new JObject() { ["items"] = new JArray("-name") },
				["metadata"] = new JObject() { ["countAll"] = true },
				["project"] = Fields("name")
			};

			JToken result = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", lookup), HttpStatusCode.OK);

			Assert.Equal("Weather", (String)Assert.Single(result["items"])["name"]);
			Assert.Equal(11, (int)result["count"]);
			String query = Uri.UnescapeDataString(Assert.Single(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch).Uri.Query);
			Assert.All(new String[] { "like=*wea*", "offset=10", "count=10", "orderBy=name", "direction=-1" }, x => Assert.Contains(x, query));
		}

		[Fact]
		public async Task Query_without_a_page_returns_the_first_100()
		{
			this.Services.AnswerDatasets(Numbered(150));
			JObject lookup = new JObject() { ["metadata"] = new JObject() { ["countAll"] = true }, ["project"] = Fields("name") };

			JToken result = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", lookup), HttpStatusCode.OK);

			Assert.Equal(Enumerable.Range(0, 100), result["items"].Select(x => (int)x["name"]));
			Assert.Equal(150, (int)result["count"]);
		}

		[Theory]
		[InlineData(20, 20, 20)]
		[InlineData(30, 20, 20)]
		[InlineData(90, 20, 20)]
		[InlineData(140, 20, 10)]
		[InlineData(150, 20, 0)]
		public async Task Query_returns_exactly_the_requested_page(int offset, int size, int expected)
		{
			this.Services.AnswerDatasets(Numbered(150));
			JObject lookup = new JObject()
			{
				["page"] = new JObject() { ["offset"] = offset, ["size"] = size },
				["order"] = new JObject() { ["items"] = new JArray("name") },
				["project"] = Fields("name")
			};

			JToken result = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", lookup), HttpStatusCode.OK);

			Assert.Equal(Enumerable.Range(offset, expected), result["items"].Select(x => (int)x["name"]));
			Assert.Equal(expected, (int)result["count"]);
		}

		//not through the API, because it refuses a page of more than 100
		[Theory]
		[InlineData(null, null, 0, 400)]
		[InlineData(0, 300, 0, 300)]
		[InlineData(50, 250, 50, 250)]
		[InlineData(350, 250, 350, 50)]
		[InlineData(10, 0, 10, 0)]
		public async Task Page_of_any_size_is_read_completely(int? offset, int? size, int first, int expected)
		{
			this.Services.AnswerDatasets(Numbered(400));

			DatasetHttpQuery.QueryResult result = await this.InServicesAsync(services =>
			{
				services.GetRequiredService<RequestTokenIntercepted>().AccessToken = new TestUser("dg_admin").Token();
				DatasetHttpQuery query = services.GetRequiredService<QueryFactory>().Query<DatasetHttpQuery>();
				if (size.HasValue) query.Page = new Paging() { Offset = offset.Value, Size = size.Value };
				return query.CollectAsync();
			});

			Assert.Equal(Enumerable.Range(first, expected), result.Items.Select(x => int.Parse(x.Name)));
			Assert.Equal((first, expected, 400), (result.Offset, result.Count, result.Total));
		}

		[Fact]
		public async Task Special_characters_in_a_filter_do_not_change_the_request()
		{
			this.Services.AnswerDatasets();
			String text = "rain & snow&status=ready #1 +ü%";
			JObject lookup = new JObject() { ["like"] = text, ["license"] = text, ["project"] = Fields("id") };

			await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", lookup), HttpStatusCode.OK);

			Dictionary<String, StringValues> query = QueryHelpers.ParseQuery(Assert.Single(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch).Uri.Query);
			Assert.Equal($"*{text}*", query["like"]);
			Assert.Equal(text, query["license"]);
			Assert.False(query.ContainsKey("status"));
		}

		[Fact]
		public async Task Query_by_collection_returns_only_its_datasets()
		{
			TestUser admin = new TestUser("dg_admin");
			Guid inside = Guid.NewGuid();
			Guid outside = Guid.NewGuid();
			this.Services.AnswerDatasets((inside, "Weather"), (outside, "Rivers"));
			Guid collectionId = await this.AddCollectionAsync();
			Guid emptyId = await this.AddCollectionAsync();
			await ReadAsync(await this.PostAsync(admin, $"/api/collection/{collectionId}/dataset/{inside}?f=id"), HttpStatusCode.OK);

			JToken found = await ReadAsync(await this.PostAsync(admin, "/api/dataset/query", InCollection(collectionId, inside, outside)), HttpStatusCode.OK);
			Assert.Equal(inside.ToString(), (String)Assert.Single(found["items"])["id"]);
			this.Services.Requests.Clear();

			//without this check, all datasets would be returned
			foreach (JObject lookup in new JObject[] { InCollection(collectionId, outside), InCollection(emptyId, inside), InCollection(Guid.NewGuid(), inside) })
			{
				Assert.Empty((await ReadAsync(await this.PostAsync(admin, "/api/dataset/query", lookup), HttpStatusCode.OK))["items"]);
			}
			Assert.DoesNotContain(this.Services.Requests, x => x.Url == SimulatedServices.DatasetSearch);
		}

		[Fact]
		public async Task Properties_need_a_grant_on_the_same_dataset()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = Guid.NewGuid();
			Guid other = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, id, "dg_ds-browse");
			this.Services.AnswerDatasets((id, "Weather"), (other, "Rivers"));

			JToken properties = await ReadAsync(await this.GetAsync(user, $"/api/dataset/{id}/properties?f=dataset.name"), HttpStatusCode.OK);
			Assert.Equal("Weather", (String)properties["dataset"]["name"]);

			await ReadErrorAsync(await this.GetAsync(user, $"/api/dataset/{other}/properties?f=dataset.name"), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Failing_service_is_reported_in_the_common_error_format()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, HttpStatusCode.InternalServerError, "internal details");

			JToken error = await ReadErrorAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/dataset/{Guid.NewGuid()}?f=id"), HttpStatusCode.FailedDependency, UnderpinningService);

			JToken cause = Assert.Single(error["causes"]);
			Assert.Equal("data-model-management", (String)cause["source"]);
			Assert.Equal(500, (int)cause["statusCode"]);
			Assert.DoesNotContain("internal details", error.ToString());
		}

		[Fact]
		public async Task Unreachable_service_is_reported_as_failing()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, x => throw new HttpRequestException("unreachable"));

			await ReadErrorAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/dataset/{Guid.NewGuid()}?f=id"), HttpStatusCode.FailedDependency, UnderpinningService);
		}

		[Fact]
		public async Task Unreadable_answer_of_a_service_is_reported()
		{
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, HttpStatusCode.OK, "<html>not json</html>");

			JToken error = await ReadErrorAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/dataset/{Guid.NewGuid()}?f=id"), HttpStatusCode.BadGateway, IncompatibleResponse);

			Assert.Equal("data-model-management", (String)Assert.Single(error["causes"])["source"]);
		}

		[Theory]
		[InlineData(Recommender, "recommendation")]
		[InlineData(Packaging, "packaged")]
		[InlineData(CrossDatasetDiscovery, "crossDatasetDiscovery")]
		public async Task Failing_service_leaves_out_only_its_own_feature(String failingService, String missingFeature)
		{
			Guid id = Guid.NewGuid();
			this.Services.AnswerDatasets((id, "Weather"));
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(Recommender), HttpStatusCode.OK, $"{{'{id}':true}}");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(Packaging), HttpStatusCode.OK, "{'missing_ids':[]}");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(CrossDatasetDiscovery), HttpStatusCode.OK, $"{{'datasets':[{{'dataset_id':'{id}','status':'available'}}]}}");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(failingService), HttpStatusCode.InternalServerError, "");

			JToken dataset = await ReadAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/dataset/{id}?f=name&f=features"), HttpStatusCode.OK);

			Assert.Equal("Weather", (String)dataset["name"]);
			Assert.Null(dataset["features"][missingFeature]);
			Assert.Equal(3, dataset["features"].Count());
		}

		[Fact]
		public async Task Dataset_is_returned_when_all_services_of_its_features_fail()
		{
			this.Services.AnswerDatasets((Guid.NewGuid(), "Weather"));
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(Recommender), HttpStatusCode.Forbidden, "");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(Packaging), HttpStatusCode.OK, "<html>not json</html>");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(CrossDatasetDiscovery), x => throw new HttpRequestException("unreachable"));

			JToken result = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/dataset/query", new JObject() { ["project"] = Fields("name", "features") }), HttpStatusCode.OK);

			JToken dataset = Assert.Single(result["items"]);
			Assert.Equal("Weather", (String)dataset["name"]);
			Assert.True((Boolean)dataset["features"]["profiled"]);
			Assert.Single(dataset["features"]);
		}

		[Fact]
		public async Task Feature_is_false_when_its_service_does_not_know_the_dataset()
		{
			Guid id = Guid.NewGuid();
			this.Services.AnswerDatasetProfiles(SimulatedServices.Dataset(id, "Weather", "loaded"));
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(Recommender), HttpStatusCode.OK, $"{{'{id}':false}}");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(Packaging), HttpStatusCode.OK, $"{{'missing_ids':['{id}']}}");
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve(CrossDatasetDiscovery), HttpStatusCode.OK, $"{{'datasets':[{{'dataset_id':'{id}','status':'not_indexed'}}]}}");

			JToken dataset = await ReadAsync(await this.GetAsync(new TestUser("dg_admin"), $"/api/dataset/{id}?f=features"), HttpStatusCode.OK);

			Assert.False((Boolean)dataset["features"]["profiled"]);
			Assert.False((Boolean)dataset["features"]["recommendation"]);
			Assert.False((Boolean)dataset["features"]["packaged"]);
			Assert.False((Boolean)dataset["features"]["crossDatasetDiscovery"]);
		}

		private static JObject InCollection(Guid collectionId, params Guid[] ids)
		{
			return new JObject() { ["collectionIds"] = new JArray(collectionId), ["ids"] = new JArray(ids), ["project"] = Fields("id") };
		}

		//each dataset has its position as its name
		private static (Guid Id, String Name)[] Numbered(int count)
		{
			return Enumerable.Range(0, count).Select(x => (Guid.NewGuid(), x.ToString())).ToArray();
		}
	}
}
