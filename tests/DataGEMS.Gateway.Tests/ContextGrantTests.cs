using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class ContextGrantTests : GatewayTest
	{
		private const int Forbidden = 101;
		private const String Url = "/api/principal/context-grants";

		public ContextGrantTests(GatewayFixture gateway) : base(gateway) { }

		[Theory]
		[InlineData("dataset", "dg_ds-manage", "dg_ds-browse")]
		[InlineData("collection", "dg_col-manage", "dg_col-browse")]
		public async Task Manager_can_give_and_remove_a_role_and_it_takes_effect_at_once(String kind, String managing, String given)
		{
			Guid targetId = await this.AddTargetAsync(kind);
			TestUser manager = new TestUser("dg_user");
			this.Grant(kind, manager, targetId, managing);
			TestUser user = new TestUser("dg_user");
			Guid userId = await this.RegisterAsync(user);
			String target = $"/api/{kind}/{targetId}?f=id";
			String grant = $"{Url}/user/{userId}/{kind}/{targetId}/role/{given}";
			await ReadErrorAsync(await this.GetAsync(user, target), HttpStatusCode.Forbidden, Forbidden);

			await ReadAsync(await this.PostAsync(manager, grant), HttpStatusCode.OK);
			await ReadAsync(await this.GetAsync(user, target), HttpStatusCode.OK);

			await ReadAsync(await this.DeleteAsync(manager, grant), HttpStatusCode.OK);
			await ReadErrorAsync(await this.GetAsync(user, target), HttpStatusCode.Forbidden, Forbidden);
		}

		[Theory]
		[InlineData("dataset", "dg_ds-manage", "dg_ds-browse")]
		[InlineData("collection", "dg_col-manage", "dg_col-browse")]
		public async Task Manager_can_give_and_remove_a_role_of_a_user_group(String kind, String managing, String given)
		{
			Guid targetId = await this.AddTargetAsync(kind);
			TestUser manager = new TestUser("dg_user");
			this.Grant(kind, manager, targetId, managing);
			TestUser member = new TestUser("dg_user");
			String groupId = this.Keycloak.AddUserGroup("researchers", member);
			String grant = $"{Url}/group/{groupId}/{kind}/{targetId}/role/{given}";
			String grants = $"/api/principal/group/{groupId}/context-grants";
			TestUser admin = new TestUser("dg_admin");

			await ReadAsync(await this.PostAsync(manager, grant), HttpStatusCode.OK);
			Assert.Equal(given, (String)Assert.Single(await ReadAsync(await this.GetAsync(admin, grants), HttpStatusCode.OK))["role"]);
			JToken onTarget = await ReadAsync(await this.GetAsync(admin, $"{grants}/{kind}?id={targetId}"), HttpStatusCode.OK);
			Assert.Equal(given, (String)Assert.Single(onTarget[targetId.ToString()]));
			await ReadAsync(await this.GetAsync(member, $"/api/{kind}/{targetId}?f=id"), HttpStatusCode.OK);

			await ReadAsync(await this.DeleteAsync(manager, grant), HttpStatusCode.OK);
			Assert.Empty(await ReadAsync(await this.GetAsync(admin, grants), HttpStatusCode.OK));
		}

		[Theory]
		[InlineData("dataset", "dg_ds-manage", "dg_ds-edit")]
		[InlineData("collection", "dg_col-manage", "dg_col-edit")]
		public async Task Only_a_manager_of_the_same_target_can_change_its_roles(String kind, String managing, String notManaging)
		{
			Guid targetId = await this.AddTargetAsync(kind);
			TestUser user = new TestUser("dg_user");
			this.Grant(kind, user, targetId, notManaging);
			this.Grant(kind, user, Guid.NewGuid(), managing);
			Guid userId = await this.RegisterAsync(user);
			String groupId = this.Keycloak.AddUserGroup("researchers");

			foreach (String principal in new String[] { $"user/{userId}", $"group/{groupId}" })
			{
				String grant = $"{Url}/{principal}/{kind}/{targetId}/role/{managing}";
				await ReadErrorAsync(await this.PostAsync(user, grant), HttpStatusCode.Forbidden, Forbidden);
				await ReadErrorAsync(await this.DeleteAsync(user, grant), HttpStatusCode.Forbidden, Forbidden);
			}

			Assert.DoesNotContain(this.Services.Requests, x => x.Url.Contains("/role-mappings/"));
		}

		[Fact]
		public async Task User_can_read_their_own_grants()
		{
			Guid datasetId = Guid.NewGuid();
			Guid collectionId = Guid.NewGuid();
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");
			this.Keycloak.GrantCollection(user, collectionId, "dg_col-edit");

			JToken all = await ReadAsync(await this.GetAsync(user, "/api/principal/me/context-grants"), HttpStatusCode.OK);
			Assert.Equal(new String[] { "dg_col-edit", "dg_ds-browse" }, all.Select(x => (String)x["role"]).Order());
			JToken dataset = await ReadAsync(await this.GetAsync(user, $"/api/principal/me/context-grants/dataset?id={datasetId}"), HttpStatusCode.OK);
			Assert.Equal("dg_ds-browse", (String)Assert.Single(dataset[datasetId.ToString()]));
			JToken collection = await ReadAsync(await this.GetAsync(user, $"/api/principal/me/context-grants/collection?id={collectionId}"), HttpStatusCode.OK);
			Assert.Equal("dg_col-edit", (String)Assert.Single(collection[collectionId.ToString()]));
		}

		[Fact]
		public async Task Only_an_administrator_can_read_the_grants_of_others()
		{
			Guid datasetId = Guid.NewGuid();
			TestUser owner = new TestUser("dg_user");
			Guid collectionId = Guid.NewGuid();
			this.Keycloak.GrantDataset(owner, datasetId, "dg_ds-browse");
			this.Keycloak.GrantCollection(owner, collectionId, "dg_col-browse");
			await this.RegisterAsync(owner);
			JObject lookup = new JObject() { ["subjectId"] = owner.Subject };
			TestUser admin = new TestUser("dg_admin");

			Assert.Empty(await ReadAsync(await this.PostAsync(new TestUser("dg_user"), $"{Url}/query", lookup), HttpStatusCode.OK));

			Assert.Equal(2, (await ReadAsync(await this.PostAsync(admin, $"{Url}/query", lookup), HttpStatusCode.OK)).Count());
			Assert.Equal(2, (await ReadAsync(await this.GetAsync(admin, $"/api/principal/user/{owner.Subject}/context-grants"), HttpStatusCode.OK)).Count());
			JToken collection = await ReadAsync(await this.GetAsync(admin, $"/api/principal/user/{owner.Subject}/context-grants/collection?id={collectionId}"), HttpStatusCode.OK);
			Assert.Equal("dg_col-browse", (String)Assert.Single(collection[collectionId.ToString()]));
			JToken dataset = await ReadAsync(await this.GetAsync(admin, $"/api/principal/user/{owner.Subject}/context-grants/dataset?id={datasetId}"), HttpStatusCode.OK);
			Assert.Equal("dg_ds-browse", (String)Assert.Single(dataset[datasetId.ToString()]));
		}

		[Fact]
		public async Task Only_a_manager_can_see_who_has_access_to_a_dataset()
		{
			Guid datasetId = Guid.NewGuid();
			TestUser manager = new TestUser("dg_user");
			this.Keycloak.GrantDataset(manager, datasetId, "dg_ds-manage");
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");
			String url = $"{Url}/dataset?id={datasetId}";

			JToken dataset = Assert.Single(await ReadAsync(await this.GetAsync(manager, url), HttpStatusCode.OK));
			Assert.Equal(new String[] { manager.Subject, user.Subject }.Order(), dataset["users"].Select(x => (String)x["id"]).Order());

			await ReadErrorAsync(await this.GetAsync(user, url), HttpStatusCode.Forbidden, Forbidden);
		}

		private async Task<Guid> AddTargetAsync(String kind)
		{
			if (kind == "collection") return await this.AddCollectionAsync();
			Guid id = Guid.NewGuid();
			this.Services.AnswerDatasets((id, "Weather"));
			return id;
		}

		private void Grant(String kind, TestUser user, Guid targetId, String role)
		{
			if (kind == "collection") this.Keycloak.GrantCollection(user, targetId, role);
			else this.Keycloak.GrantDataset(user, targetId, role);
		}
	}
}
