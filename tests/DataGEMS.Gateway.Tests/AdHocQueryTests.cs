using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class AdHocQueryTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const int ModelValidation = 102;
		private const int NotFound = 113;
		private const String Service = $"{SimulatedServices.DataModelManagement}/polyglot/query";
		private const String Evaluate = "/api/search/ad-hoc/evaluate?f=id";

		public AdHocQueryTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task User_with_a_grant_can_run_a_query_and_read_its_result()
		{
			Guid datasetId = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-power-search");
			Guid resultId = Guid.NewGuid();
			Guid id = await this.RunAsync(user, datasetId, resultId);

			JToken read = await ReadAsync(await this.GetAsync(user, $"/api/search/ad-hoc/{id}?f=id&f=user.id"), HttpStatusCode.OK);
			Assert.Equal(id.ToString(), (String)read["id"]);

			this.Services.Answer(HttpMethod.Get, $"{Service}/result/{resultId}", HttpStatusCode.OK, "\"city,rain\"");
			HttpResponseMessage preview = await this.GetAsync(user, $"/api/search/ad-hoc/{id}/preview/5");
			Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
			Assert.Contains("city,rain", await preview.Content.ReadAsStringAsync());
			Assert.Contains("5", Assert.Single(this.Services.Requests, x => x.Url == $"{Service}/result/{resultId}").Uri.Query);

			HttpResponseMessage download = await this.GetAsync(user, $"/api/storage/download/ad-hoc-query/{id}");
			Assert.Equal(HttpStatusCode.OK, download.StatusCode);
			Assert.Equal("city,rain\nAthens,3", await download.Content.ReadAsStringAsync());
		}

		[Fact]
		public async Task Result_of_someone_else_cannot_be_read()
		{
			Guid datasetId = Guid.NewGuid();
			TestUser owner = new TestUser("dg_user");
			this.Keycloak.GrantDataset(owner, datasetId, "dg_ds-power-search");
			TestUser other = new TestUser("dg_user");
			this.Keycloak.GrantDataset(other, datasetId, "dg_ds-power-search");
			Guid id = await this.RunAsync(owner, datasetId, Guid.NewGuid());
			Guid own = await this.RunAsync(other, datasetId, Guid.NewGuid());

			await ReadErrorAsync(await this.GetAsync(other, $"/api/search/ad-hoc/{id}?f=id"), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.GetAsync(other, $"/api/search/ad-hoc/{id}/preview/5"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.GetAsync(other, $"/api/storage/download/ad-hoc-query/{id}"), HttpStatusCode.NotFound, NotFound);
			JToken result = await ReadAsync(await this.PostAsync(other, "/api/search/ad-hoc/query", new JObject() { ["ids"] = new JArray(id, own), ["project"] = Fields("id") }), HttpStatusCode.OK);
			Assert.Equal(new String[] { own.ToString() }, result["items"].Select(x => (String)x["id"]));
		}

		[Fact]
		public async Task Grant_is_needed_on_every_dataset_of_the_query()
		{
			Guid granted = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, granted, "dg_ds-power-search");
			Guid other = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, other, "dg_ds-browse", "dg_ds-search");

			await ReadErrorAsync(await this.PostAsync(user, Evaluate, Query(granted, other)), HttpStatusCode.Forbidden, Forbidden);

			Assert.DoesNotContain(this.Services.Requests, x => x.Url == Service);
		}

		[Fact]
		public async Task Query_without_a_dataset_is_invalid()
		{
			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_admin"), Evaluate, new JObject() { ["query"] = "SELECT 1" }), HttpStatusCode.BadRequest, ModelValidation);
		}

		private async Task<Guid> RunAsync(TestUser user, Guid datasetId, Guid resultId)
		{
			String path = Path.Combine(this.Storage, $"{resultId}.csv");
			Directory.CreateDirectory(this.Storage);
			await File.WriteAllTextAsync(path, "city,rain\nAthens,3");
			JArray nodes = new JArray(
				SimulatedServices.Node(resultId, new JObject() { ["archivedAt"] = "s3://results" }, "sc:Dataset"),
				SimulatedServices.Node(Guid.NewGuid(), new JObject() { ["contentUrl"] = path, ["name"] = "result.csv", ["encodingFormat"] = "text/csv" }, "cr:FileObject", "Data"));
			JObject answer = new JObject() { ["code"] = 200, ["ap"] = new JObject() { ["nodes"] = nodes, ["edges"] = new JArray() } };
			this.Services.Answer(HttpMethod.Post, Service, HttpStatusCode.OK, answer.ToString());

			return (Guid)(await ReadAsync(await this.PostAsync(user, Evaluate, Query(datasetId)), HttpStatusCode.OK))["id"];
		}

		private static JObject Query(params Guid[] datasetIds)
		{
			return new JObject()
			{
				["query"] = "SELECT * FROM {{table}}",
				["arguments"] = new JArray(datasetIds.Select((x, i) => new JObject() { ["argName"] = $"table{i}", ["fileObjectId"] = Guid.NewGuid(), ["datasetId"] = x }))
			};
		}
	}
}
