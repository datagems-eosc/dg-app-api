using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class UserTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const int ModelValidation = 102;
		private const String Orcid = "0000-0002-1825-0097";

		public UserTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Administrator_can_find_a_user()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.RegisterAsync(user);
			TestUser admin = new TestUser("dg_admin");

			JToken read = await ReadAsync(await this.GetAsync(admin, $"/api/user/{id}?f=email"), HttpStatusCode.OK);
			Assert.Equal($"{user.Subject}@test.invalid", (String)read["email"]);
			JToken found = await ReadAsync(await this.PostAsync(admin, "/api/user/query", new JObject() { ["idpSubjectIds"] = new JArray(user.Subject), ["project"] = Fields("id") }), HttpStatusCode.OK);
			Assert.Equal(id.ToString(), (String)Assert.Single(found["items"])["id"]);
		}

		[Fact]
		public async Task User_sees_only_the_user_groups_that_they_are_in()
		{
			TestUser user = new TestUser("dg_user");
			String own = this.Keycloak.AddUserGroup("own", user);
			String other = this.Keycloak.AddUserGroup("other");
			JObject lookup = new JObject() { ["project"] = Fields("id", "name") };

			JToken seen = await ReadAsync(await this.PostAsync(user, "/api/user/group/query", lookup), HttpStatusCode.OK);
			Assert.Equal(new String[] { own }, seen["items"].Select(x => (String)x["id"]));
			JToken all = await ReadAsync(await this.PostAsync(new TestUser("dg_admin"), "/api/user/group/query", lookup), HttpStatusCode.OK);
			Assert.Equal(new String[] { own, other }.Order(), all["items"].Select(x => (String)x["id"]).Order());
		}

		[Fact]
		public async Task Profile_is_read_and_changed_with_the_token_of_the_user()
		{
			TestUser user = new TestUser("dg_user");
			await this.RegisterAsync(user);
			this.Services.Requests.Clear();
			this.Services.Answer(HttpMethod.Get, SimulatedServices.UserProfilerMe, HttpStatusCode.OK, "{\"affiliation\":\"Test University\"}");
			this.Services.Answer(HttpMethod.Patch, SimulatedServices.UserProfilerMe, HttpStatusCode.OK, "{\"affiliation\":\"Another University\"}");
			this.Services.Answer(HttpMethod.Get, $"{SimulatedServices.UserProfilerMe}/keywords", HttpStatusCode.OK, "{\"status\":\"ready\",\"keywords\":[]}");

			JToken profile = await ReadAsync(await this.GetAsync(user, "/api/user/profile/me?f=affiliation"), HttpStatusCode.OK);
			Assert.Equal("Test University", (String)profile["affiliation"]);
			JToken changed = await ReadAsync(await this.PostAsync(user, "/api/user/profile/me/persist?f=affiliation", new JObject() { ["affiliation"] = "Another University" }), HttpStatusCode.OK);
			Assert.Equal("Another University", (String)changed["affiliation"]);
			JToken keywords = await ReadAsync(await this.GetAsync(user, "/api/user/profile/me/keywords?f=status"), HttpStatusCode.OK);
			Assert.Equal("ready", (String)keywords["status"]);

			List<SimulatedRequest> requests = this.Services.Requests.Where(x => x.Url.StartsWith(SimulatedServices.UserProfilerMe)).ToList();
			Assert.Equal(3, requests.Count);
			Assert.All(requests, x => Assert.Equal($"Bearer {SimulatedServices.ExchangedToken(user)}", x.Message.Headers.Authorization.ToString()));
			Assert.Contains("Another University", requests.Single(x => x.Method == HttpMethod.Patch).Body);
		}

		[Fact]
		public async Task Orcid_can_be_linked_looked_up_and_unlinked()
		{
			TestUser user = new TestUser("dg_user");
			String url = $"{SimulatedServices.UserProfilerMe}/orcid";
			this.Services.Answer(HttpMethod.Put, url, HttpStatusCode.OK, "{}");
			this.Services.Answer(HttpMethod.Delete, url, HttpStatusCode.OK, "{}");
			this.Services.Answer(HttpMethod.Get, $"https://user-profiler.invalid/orcid/{Orcid}/summary", HttpStatusCode.OK, $"{{\"id\":\"{Orcid}\",\"name\":\"Test Researcher\"}}");

			await ReadAsync(await this.PostAsync(user, "/api/user/profile/me/orcid/persist?f=orcid.id", new JObject() { ["id"] = Orcid }), HttpStatusCode.OK);
			Assert.Contains(Orcid, Assert.Single(this.Services.Requests, x => x.Method == HttpMethod.Put && x.Url == url).Body);
			JToken summary = await ReadAsync(await this.GetAsync(user, $"/api/user/profile/orcid/{Orcid}/summary?f=name"), HttpStatusCode.OK);
			Assert.Equal("Test Researcher", (String)summary["name"]);
			await ReadAsync(await this.DeleteAsync(user, "/api/user/profile/me/orcid"), HttpStatusCode.OK);
			Assert.Single(this.Services.Requests, x => x.Method == HttpMethod.Delete && x.Url == url);

			await ReadErrorAsync(await this.GetAsync(new TestUser(), $"/api/user/profile/orcid/{Orcid}/summary?f=name"), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Profile_without_an_affiliation_is_invalid()
		{
			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_user"), "/api/user/profile/me/persist?f=affiliation", new JObject()), HttpStatusCode.BadRequest, ModelValidation);
		}
	}
}
