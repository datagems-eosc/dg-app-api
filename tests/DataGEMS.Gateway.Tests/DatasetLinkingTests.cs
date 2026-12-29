using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class DatasetLinkingTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const String Service = "https://dataset-linking.invalid/jobs";
		private const String Url = "/api/dataset/linking";

		public DatasetLinkingTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Only_the_user_who_started_a_refinement_can_read_it()
		{
			Guid jobId = Guid.NewGuid();
			this.Services.Answer(HttpMethod.Post, $"{Service}/refine", x => SimulatedServices.Json(new JObject() { ["job_id"] = jobId, ["status"] = "Pending" }));
			this.Services.Answer(HttpMethod.Get, $"{Service}/{jobId}", HttpStatusCode.OK, "{\"status\":\"Completed\"}");
			this.Services.Answer(HttpMethod.Get, $"{Service}/{jobId}/result", HttpStatusCode.OK, "\"the links\"");
			Guid first = Guid.NewGuid();
			Guid second = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, first, "dg_ds-edit");
			this.Keycloak.GrantDataset(user, second, "dg_ds-edit");

			HttpResponseMessage started = await this.PostAsync(user, $"{Url}/refinement", Refinement(first, second));
			Assert.Equal(HttpStatusCode.OK, started.StatusCode);
			JValue id = new JValue((await started.Content.ReadAsStringAsync()).Trim('"'));
			Assert.Equal(HttpStatusCode.OK, (await this.PostAsync(user, $"{Url}/status", id)).StatusCode);
			HttpResponseMessage result = await this.PostAsync(user, $"{Url}/result", id);
			Assert.Equal(HttpStatusCode.OK, result.StatusCode);
			Assert.Contains("the links", await result.Content.ReadAsStringAsync());

			//not even an administrator can read it
			foreach (TestUser other in new TestUser[] { new TestUser("dg_user"), new TestUser("dg_admin") })
			{
				await ReadErrorAsync(await this.PostAsync(other, $"{Url}/status", id), HttpStatusCode.Forbidden, Forbidden);
				await ReadErrorAsync(await this.PostAsync(other, $"{Url}/result", id), HttpStatusCode.Forbidden, Forbidden);
			}
			await ReadErrorAsync(await this.PostAsync(user, $"{Url}/result", new JValue(jobId.ToString())), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Refinement_needs_a_grant_to_edit_both_datasets()
		{
			Guid editable = Guid.NewGuid();
			Guid readable = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, editable, "dg_ds-edit");
			this.Keycloak.GrantDataset(user, readable, "dg_ds-browse");

			await ReadErrorAsync(await this.PostAsync(user, $"{Url}/refinement", Refinement(editable, readable)), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(user, $"{Url}/refinement", Refinement(readable, editable)), HttpStatusCode.Forbidden, Forbidden);
		}

		private static JObject Refinement(Guid first, Guid second)
		{
			return new JObject() { ["id1"] = first, ["id2"] = second };
		}
	}
}
