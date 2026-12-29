using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class PilotTests : GatewayTest
	{
		private static readonly String CorpusAnalysis = TestConfiguration.Resolve("%{CrossDatasetDiscoveryBaseUrl}%corpus-analysis-search/");
		private static readonly String LinguisticFeatures = TestConfiguration.Resolve("%{InDataExplorationBaseUrl}%linguisticFeatures");

		public PilotTests(GatewayFixture gateway) : base(gateway) { }

		[Theory]
		[InlineData("videos")]
		[InlineData("documents")]
		public async Task Mathe_materials_are_recommended(String kind)
		{
			this.Services.Answer(HttpMethod.Post, TestConfiguration.Resolve($"%{{DatasetRecommenderBaseUrl}}%mathe/recommend/{kind}"), HttpStatusCode.OK, "{\"question_id\":7,\"recommendations\":[{\"material_id\":42}]}");
			JObject lookup = new JObject() { ["questionId"] = 7, ["question"] = "What is a derivative?", ["recommendedMaterialsCount"] = 1 };

			JToken response = await ReadAsync(await this.PostAsync(new TestUser("dg_user"), $"/api/pilot/mathe/recommend/{kind}", lookup), HttpStatusCode.OK);
			Assert.Contains("42", response["result"].ToString());

			await ReadErrorAsync(await this.PostAsync(new TestUser(), $"/api/pilot/mathe/recommend/{kind}", lookup), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Linguistic_features_are_based_on_the_texts_that_were_found()
		{
			this.Services.Answer(HttpMethod.Post, CorpusAnalysis, x => SimulatedServices.Json(new JObject()
			{
				["query_time"] = 0.1,
				["results"] = new JArray(new JObject() { ["content"] = "a text about rain", ["dataset_id"] = Guid.NewGuid(), ["object_id"] = Guid.NewGuid(), ["similarity"] = 0.9 })
			}));
			this.Services.Answer(HttpMethod.Post, LinguisticFeatures, HttpStatusCode.OK, "{\"query_time\":0.1,\"results\":[]}");
			JObject lookup = new JObject() { ["query"] = "rain" };

			await ReadAsync(await this.PostAsync(new TestUser("dg_user"), "/api/pilot/language/linguistic-features", lookup), HttpStatusCode.OK);
			Assert.Contains("a text about rain", Assert.Single(this.Services.Requests, x => x.Url == LinguisticFeatures).Body);

			await ReadErrorAsync(await this.PostAsync(new TestUser(), "/api/pilot/language/linguistic-features", lookup), HttpStatusCode.Forbidden, Forbidden);
		}
	}
}
