using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class CollectionTests : GatewayTest
	{
		public CollectionTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task User_with_a_grant_can_read_the_collection()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync("Granted");
			this.Keycloak.GrantCollection(user, id, "dg_col-browse");

			JToken collection = await ReadAsync(await this.GetAsync(user, $"/api/collection/{id}?f=id&f=name"), HttpStatusCode.OK);

			Assert.Equal(id.ToString(), (String)collection["id"]);
			Assert.Equal("Granted", (String)collection["name"]);
		}

		[Fact]
		public async Task Member_of_a_user_group_with_a_grant_can_read_the_collection()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync();
			this.Keycloak.GrantCollectionThroughGroup(user, "researchers", id, "dg_col-browse");

			await ReadAsync(await this.GetAsync(user, $"/api/collection/{id}?f=id"), HttpStatusCode.OK);
		}

		[Fact]
		public async Task User_without_any_grant_cannot_read_a_collection()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync();

			await ReadErrorAsync(await this.GetAsync(user, $"/api/collection/{id}?f=id"), HttpStatusCode.Forbidden, Forbidden);
		}

		[Fact]
		public async Task Grant_on_one_collection_gives_no_access_to_another()
		{
			TestUser user = new TestUser("dg_user");
			this.Keycloak.GrantCollection(user, await this.AddCollectionAsync(), "dg_col-browse");
			Guid other = await this.AddCollectionAsync();

			await ReadErrorAsync(await this.GetAsync(user, $"/api/collection/{other}?f=id"), HttpStatusCode.NotFound, NotFound);
		}

		[Fact]
		public async Task Administrator_can_read_a_collection_without_a_grant()
		{
			TestUser admin = new TestUser("dg_admin");
			Guid id = await this.AddCollectionAsync();

			await ReadAsync(await this.GetAsync(admin, $"/api/collection/{id}?f=id"), HttpStatusCode.OK);
		}

		[Fact]
		public async Task Query_returns_only_the_collections_with_a_grant()
		{
			TestUser user = new TestUser("dg_user");
			Guid granted = await this.AddCollectionAsync();
			Guid other = await this.AddCollectionAsync();
			this.Keycloak.GrantCollection(user, granted, "dg_col-browse");
			JObject lookup = new JObject() { ["ids"] = new JArray(granted, other), ["project"] = new JObject() { ["fields"] = new JArray("id") } };

			JToken result = await ReadAsync(await this.PostAsync(user, "/api/collection/query", lookup), HttpStatusCode.OK);

			Assert.Equal(new String[] { granted.ToString() }, result["items"].Select(x => (String)x["id"]));
		}

		[Fact]
		public async Task User_without_the_required_role_cannot_create_a_collection()
		{
			TestUser user = new TestUser();
			String name = $"Refused {Guid.NewGuid()}";

			await ReadErrorAsync(await this.PostAsync(user, "/api/collection/persist?f=id", Collection(null, name)), HttpStatusCode.Forbidden, Forbidden);

			Assert.False(await this.InDatabaseAsync(db => db.Collections.AnyAsync(x => x.Name == name)));
		}

		[Theory]
		[InlineData("persist", "dg_user")]
		[InlineData("persist", "dg_user", "dg_admin")]
		[InlineData("persist/deep", "dg_user")]
		[InlineData("persist/deep", "dg_user", "dg_admin")]
		public async Task Creator_gets_the_grants_on_the_collection(String action, params String[] roles)
		{
			TestUser user = new TestUser(roles);

			String id = (String)(await ReadAsync(await this.PostAsync(user, $"/api/collection/{action}?f=id", Collection(null, "Collection")), HttpStatusCode.OK))["id"];

			JToken grants = await ReadAsync(await this.GetAsync(user, $"/api/principal/me/context-grants/collection?id={id}"), HttpStatusCode.OK);
			Assert.Equal(new String[] { "dg_col-browse", "dg_col-delete", "dg_col-edit", "dg_col-manage" }, grants[id].Select(x => (String)x).Order());
		}

		[Fact]
		public async Task Creator_can_change_and_delete_the_collection()
		{
			TestUser user = new TestUser("dg_user");

			JToken created = await ReadAsync(await this.PostAsync(user, "/api/collection/persist?f=id&f=name", Collection(null, "First name")), HttpStatusCode.OK);
			Guid id = (Guid)created["id"];
			Assert.Equal("First name", (String)created["name"]);

			await ReadAsync(await this.PostAsync(user, "/api/collection/persist?f=id", Collection(id, "Second name")), HttpStatusCode.OK);
			JToken changed = await ReadAsync(await this.GetAsync(user, $"/api/collection/{id}?f=id&f=name"), HttpStatusCode.OK);
			Assert.Equal("Second name", (String)changed["name"]);

			await ReadAsync(await this.DeleteAsync(user, $"/api/collection/{id}"), HttpStatusCode.OK);
			Assert.False(await this.InDatabaseAsync(db => db.Collections.AnyAsync(x => x.Id == id)));
		}

		[Fact]
		public async Task Grant_to_read_is_not_enough_to_change_or_delete()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync("Unchanged");
			this.Keycloak.GrantCollection(user, id, "dg_col-browse");

			await ReadErrorAsync(await this.PostAsync(user, "/api/collection/persist?f=id", Collection(id, "Changed")), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.DeleteAsync(user, $"/api/collection/{id}"), HttpStatusCode.Forbidden, Forbidden);

			Assert.Equal("Unchanged", await this.InDatabaseAsync(db => db.Collections.Where(x => x.Id == id).Select(x => x.Name).SingleAsync()));
		}

		[Fact]
		public async Task Collection_without_a_name_is_invalid()
		{
			TestUser user = new TestUser("dg_user");

			JToken error = await ReadErrorAsync(await this.PostAsync(user, "/api/collection/persist?f=id", Collection(null, null)), HttpStatusCode.BadRequest, ModelValidation);

			Assert.Contains(error["context"]["errors"], x => "Name".Equals((String)x["field"], StringComparison.OrdinalIgnoreCase));
		}

		[Fact]
		public async Task Editor_can_add_and_remove_a_dataset()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync();
			this.Keycloak.GrantCollection(user, id, "dg_col-browse", "dg_col-edit");
			Guid datasetId = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");
			this.Services.AnswerDatasets((datasetId, "Weather"));

			await ReadAsync(await this.PostAsync(user, $"/api/collection/{id}/dataset/{datasetId}?f=id"), HttpStatusCode.OK);
			JToken collection = await ReadAsync(await this.GetAsync(user, $"/api/collection/{id}?f=datasets.id&f=datasets.name"), HttpStatusCode.OK);
			Assert.Equal("Weather", (String)Assert.Single(collection["datasets"])["name"]);

			await ReadAsync(await this.DeleteAsync(user, $"/api/collection/{id}/dataset/{datasetId}?f=id"), HttpStatusCode.OK);
			Assert.Empty(await this.DatasetsAsync(id));
			await ReadErrorAsync(await this.DeleteAsync(user, $"/api/collection/{id}/dataset/{datasetId}?f=id"), HttpStatusCode.NotFound, NotFound);
		}

		[Fact]
		public async Task Dataset_that_the_user_cannot_see_is_not_added()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync();
			this.Keycloak.GrantCollection(user, id, "dg_col-browse", "dg_col-edit");
			this.Services.AnswerDatasets();

			await ReadErrorAsync(await this.PostAsync(user, $"/api/collection/{id}/dataset/{Guid.NewGuid()}?f=id"), HttpStatusCode.NotFound, NotFound);

			Assert.Empty(await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Grant_to_read_is_not_enough_to_change_the_datasets()
		{
			TestUser editor = new TestUser("dg_admin");
			TestUser user = new TestUser("dg_user");
			Guid id = await this.AddCollectionAsync();
			this.Keycloak.GrantCollection(user, id, "dg_col-browse");
			Guid datasetId = Guid.NewGuid();
			Guid other = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"), (other, "Rivers"));
			await ReadAsync(await this.PostAsync(editor, $"/api/collection/{id}/dataset/{datasetId}?f=id"), HttpStatusCode.OK);

			await ReadErrorAsync(await this.PostAsync(user, $"/api/collection/{id}/dataset/{other}?f=id"), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.DeleteAsync(user, $"/api/collection/{id}/dataset/{datasetId}?f=id"), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id, other)), HttpStatusCode.Forbidden, Forbidden);

			Assert.Equal(new Guid[] { datasetId }, await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Saved_list_of_datasets_replaces_the_earlier_one()
		{
			TestUser user = new TestUser("dg_user");
			Guid first = Guid.NewGuid();
			Guid second = Guid.NewGuid();
			this.Services.AnswerDatasets((first, "Weather"), (second, "Rivers"));
			JObject model = WithDatasets(null, first);
			model["code"] = "code";
			model["name"] = "Collection";

			JToken created = await ReadAsync(await this.PostAsync(user, "/api/collection/persist/deep?f=id", model), HttpStatusCode.OK);
			Guid id = (Guid)created["id"];
			Assert.Equal(new Guid[] { first }, await this.DatasetsAsync(id));

			await ReadAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id, second)), HttpStatusCode.OK);
			Assert.Equal(new Guid[] { second }, await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Query_returns_the_requested_page_and_the_total()
		{
			TestUser admin = new TestUser("dg_admin");
			String prefix = Guid.NewGuid().ToString();
			foreach (String name in new String[] { "C", "A", "D", "B", "E" }) await this.AddCollectionAsync($"{prefix} {name}");

			foreach ((int offset, int size, String order, String expected) in new (int, int, String, String)[] { (0, 2, "name", "AB"), (2, 2, "name", "CD"), (4, 2, "name", "E"), (5, 2, "name", ""), (0, 2, "-name", "ED") })
			{
				JObject lookup = new JObject()
				{
					["like"] = $"{prefix}%",
					["page"] = new JObject() { ["offset"] = offset, ["size"] = size },
					["order"] = new JObject() { ["items"] = new JArray(order) },
					["metadata"] = new JObject() { ["countAll"] = true },
					["project"] = Fields("name")
				};

				JToken result = await ReadAsync(await this.PostAsync(admin, "/api/collection/query", lookup), HttpStatusCode.OK);

				Assert.Equal(expected, String.Concat(result["items"].Select(x => ((String)x["name"]).Last())));
				Assert.Equal(5, (int)result["count"]);
			}
		}

		[Fact]
		public async Task Special_characters_are_saved_and_found()
		{
			TestUser user = new TestUser("dg_user");
			String name = $"Βροχή 🌧 '; -- \"{Guid.NewGuid()}\" <b>";

			JToken created = await ReadAsync(await this.PostAsync(user, "/api/collection/persist?f=id&f=name", Collection(null, name)), HttpStatusCode.OK);
			Assert.Equal(name, (String)created["name"]);

			JToken result = await ReadAsync(await this.PostAsync(user, "/api/collection/query", new JObject() { ["like"] = name, ["project"] = Fields("id") }), HttpStatusCode.OK);
			Assert.Equal((String)created["id"], (String)Assert.Single(result["items"])["id"]);
		}

		[Fact]
		public async Task Saved_list_of_datasets_can_have_duplicates_and_can_be_emptied()
		{
			TestUser user = new TestUser("dg_user");
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"));
			Guid id = (Guid)(await ReadAsync(await this.PostAsync(user, "/api/collection/persist?f=id", Collection(null, "Collection")), HttpStatusCode.OK))["id"];

			await ReadAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id, datasetId, datasetId)), HttpStatusCode.OK);
			Assert.Equal(new Guid[] { datasetId }, await this.DatasetsAsync(id));

			await ReadAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id)), HttpStatusCode.OK);
			Assert.Empty(await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Long_list_of_datasets_is_saved_and_read_completely()
		{
			TestUser user = new TestUser("dg_user");
			Guid[] visible = Enumerable.Range(0, 250).Select(x => Guid.NewGuid()).ToArray();
			Guid[] requested = visible.Append(Guid.NewGuid()).ToArray();
			foreach (Guid datasetId in visible) this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");
			this.Services.AnswerDatasets(visible.Select(x => (x, "Weather")).ToArray());
			JObject model = WithDatasets(null, requested);
			model["code"] = "code";
			model["name"] = "Collection";

			Guid id = (Guid)(await ReadAsync(await this.PostAsync(user, "/api/collection/persist/deep?f=id", model), HttpStatusCode.OK))["id"];
			Assert.Equal(visible.Order(), (await this.DatasetsAsync(id)).Order());

			await ReadAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id, requested)), HttpStatusCode.OK);
			Assert.Equal(visible.Order(), (await this.DatasetsAsync(id)).Order());

			JToken collection = await ReadAsync(await this.GetAsync(user, $"/api/collection/{id}?f=datasets.id"), HttpStatusCode.OK);
			Assert.Equal(visible.Order(), collection["datasets"].Select(x => (Guid)x["id"]).Order());
		}

		[Fact]
		public async Task List_of_datasets_is_unchanged_when_only_a_part_of_the_new_one_can_be_checked()
		{
			TestUser user = new TestUser("dg_user");
			Guid[] datasetIds = Enumerable.Range(0, 150).Select(x => Guid.NewGuid()).ToArray();
			this.Services.AnswerDatasets(datasetIds.Select(x => (x, "Weather")).ToArray());
			Guid id = (Guid)(await ReadAsync(await this.PostAsync(user, "/api/collection/persist?f=id", Collection(null, "Collection")), HttpStatusCode.OK))["id"];
			await ReadAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id, datasetIds[0])), HttpStatusCode.OK);
			this.Services.Answer(HttpMethod.Get, SimulatedServices.DatasetSearch, x => x.Uri.Query.Contains("offset=100")
				? SimulatedServices.Response(HttpStatusCode.InternalServerError)
				: SimulatedServices.Json(new JObject() { ["code"] = 200, ["datasets"] = new JArray(datasetIds.Take(100).Select(y => SimulatedServices.Dataset(y, "Weather"))), ["offset"] = 0, ["count"] = 100, ["total"] = 150 }));

			await ReadErrorAsync(await this.PostAsync(user, "/api/collection/patch/dataset?f=id", WithDatasets(id, datasetIds)), HttpStatusCode.FailedDependency, UnderpinningService);

			Assert.Equal(new Guid[] { datasetIds[0] }, await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Collection_that_does_not_exist_is_not_found()
		{
			TestUser admin = new TestUser("dg_admin");
			Guid id = Guid.NewGuid();
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"));

			await ReadErrorAsync(await this.GetAsync(admin, $"/api/collection/{id}?f=id"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.PostAsync(admin, "/api/collection/persist?f=id", Collection(id, "Name")), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.PostAsync(admin, "/api/collection/patch/dataset?f=id", WithDatasets(id)), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.PostAsync(admin, $"/api/collection/{id}/dataset/{datasetId}?f=id"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.DeleteAsync(admin, $"/api/collection/{id}"), HttpStatusCode.NotFound, NotFound);
		}

		private Task<List<Guid>> DatasetsAsync(Guid collectionId)
		{
			return this.InDatabaseAsync(db => db.DatasetCollections.Where(x => x.CollectionId == collectionId).Select(x => x.DatasetId).ToListAsync());
		}

		private static JObject WithDatasets(Guid? id, params Guid[] datasetIds)
		{
			return new JObject() { ["id"] = id, ["datasets"] = new JArray(datasetIds) };
		}

		private static JObject Collection(Guid? id, String name)
		{
			return new JObject() { ["id"] = id, ["code"] = "code", ["name"] = name };
		}
	}
}
