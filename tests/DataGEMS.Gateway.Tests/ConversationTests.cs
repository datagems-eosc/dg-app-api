using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class ConversationTests : GatewayTest
	{
		private static readonly String Recommendations = TestConfiguration.Resolve(SimulatedServices.QueryRecommendationTemplate);

		public ConversationTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Owner_can_read_change_and_delete_the_conversation()
		{
			TestUser user = new TestUser("dg_user");
			JToken created = await this.AddConversationAsync(user, "First name");
			Guid id = (Guid)created["id"];

			await ReadAsync(await this.PostAsync(user, "/api/conversation/me/persist?f=id", new JObject() { ["id"] = id, ["name"] = "Second name", ["eTag"] = created["eTag"] }), HttpStatusCode.OK);
			JToken changed = await ReadAsync(await this.GetAsync(user, $"/api/conversation/{id}?f=id&f=name"), HttpStatusCode.OK);
			Assert.Equal("Second name", (String)changed["name"]);

			await ReadAsync(await this.DeleteAsync(user, $"/api/conversation/{id}"), HttpStatusCode.OK);
			Assert.Equal(IsActive.Inactive, await this.InDatabaseAsync(db => db.Conversations.Where(x => x.Id == id).Select(x => x.IsActive).SingleAsync()));
		}

		[Fact]
		public async Task Change_based_on_an_outdated_version_is_refused()
		{
			TestUser user = new TestUser("dg_user");
			JToken created = await this.AddConversationAsync(user, "First name");
			Guid id = (Guid)created["id"];

			await ReadAsync(await this.PostAsync(user, "/api/conversation/me/persist?f=id", new JObject() { ["id"] = id, ["name"] = "Second name", ["eTag"] = created["eTag"] }), HttpStatusCode.OK);

			await ReadErrorAsync(await this.PostAsync(user, "/api/conversation/me/persist?f=id", new JObject() { ["id"] = id, ["name"] = "Third name", ["eTag"] = created["eTag"] }), HttpStatusCode.BadRequest, HashConflict);
			Assert.Equal("Second name", await this.InDatabaseAsync(db => db.Conversations.Where(x => x.Id == id).Select(x => x.Name).SingleAsync()));
		}

		[Fact]
		public async Task Change_of_the_datasets_based_on_an_outdated_version_is_refused()
		{
			TestUser user = new TestUser("dg_user");
			JToken created = await this.AddConversationAsync(user, "Name");
			Guid id = (Guid)created["id"];

			await ReadAsync(await this.PostAsync(user, "/api/conversation/me/patch/dataset?f=id", WithDatasets(id, created["eTag"], Guid.NewGuid())), HttpStatusCode.OK);

			await ReadErrorAsync(await this.PostAsync(user, "/api/conversation/me/patch/dataset?f=id", WithDatasets(id, created["eTag"], Guid.NewGuid())), HttpStatusCode.BadRequest, HashConflict);
		}

		[Fact]
		public async Task Adding_or_removing_a_dataset_changes_the_version_of_the_conversation()
		{
			TestUser user = new TestUser("dg_user");
			JToken created = await this.AddConversationAsync(user, "Name");
			Guid id = (Guid)created["id"];
			String datasetUrl = $"/api/conversation/dataset/me/{id}/{Guid.NewGuid()}?f=eTag";

			JToken added = await ReadAsync(await this.PostAsync(user, datasetUrl), HttpStatusCode.OK);
			JToken removed = await ReadAsync(await this.DeleteAsync(user, datasetUrl), HttpStatusCode.OK);

			Assert.NotEqual((String)created["eTag"], (String)added["eTag"]);
			Assert.NotEqual((String)added["eTag"], (String)removed["eTag"]);
		}

		[Fact]
		public async Task Conversation_of_someone_else_cannot_be_read_changed_or_deleted()
		{
			TestUser owner = new TestUser("dg_user");
			TestUser other = new TestUser("dg_user");
			JToken conversation = await this.AddConversationAsync(owner, "Unchanged");
			Guid id = (Guid)conversation["id"];
			Guid datasetId = Guid.NewGuid();
			Guid otherDatasetId = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"), (otherDatasetId, "Rivers"));
			await ReadAsync(await this.PostAsync(owner, $"/api/conversation/dataset/me/{id}/{datasetId}?f=id"), HttpStatusCode.OK);
			JObject changed = new JObject() { ["id"] = id, ["name"] = "Changed", ["eTag"] = conversation["eTag"] };

			await ReadErrorAsync(await this.GetAsync(other, $"/api/conversation/{id}?f=id"), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(other, "/api/conversation/me/persist?f=id", changed), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(other, "/api/conversation/me/persist/deep?f=id", changed), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(other, "/api/conversation/me/patch/dataset?f=id", WithDatasets(id, conversation["eTag"], otherDatasetId)), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(other, $"/api/conversation/dataset/me/{id}/{otherDatasetId}?f=id"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.DeleteAsync(other, $"/api/conversation/dataset/me/{id}/{datasetId}?f=id"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.DeleteAsync(other, $"/api/conversation/{id}"), HttpStatusCode.Forbidden, Forbidden);

			JToken unchanged = await ReadAsync(await this.GetAsync(owner, $"/api/conversation/{id}?f=name"), HttpStatusCode.OK);
			Assert.Equal("Unchanged", (String)unchanged["name"]);
			Assert.Equal(new Guid[] { datasetId }, await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Queries_of_the_user_return_only_their_own_conversations()
		{
			TestUser user = new TestUser("dg_user");
			TestUser other = new TestUser("dg_user");
			Guid own = (Guid)(await this.AddConversationAsync(user, "Own"))["id"];
			Guid foreign = (Guid)(await this.AddConversationAsync(other, "Foreign"))["id"];
			await this.SearchInConversationAsync(user, own);
			await this.SearchInConversationAsync(other, foreign);
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"));
			await ReadAsync(await this.PostAsync(user, $"/api/conversation/dataset/me/{own}/{datasetId}?f=id"), HttpStatusCode.OK);
			await ReadAsync(await this.PostAsync(other, $"/api/conversation/dataset/me/{foreign}/{datasetId}?f=id"), HttpStatusCode.OK);

			JToken conversations = await ReadAsync(await this.PostAsync(user, "/api/conversation/me/query", new JObject() { ["ids"] = new JArray(own, foreign), ["project"] = Fields("id") }), HttpStatusCode.OK);
			JObject inBoth = new JObject() { ["conversationIds"] = new JArray(own, foreign), ["project"] = Fields("id", "conversation.id") };
			JToken datasets = await ReadAsync(await this.PostAsync(user, "/api/conversation/dataset/me/query", inBoth), HttpStatusCode.OK);
			JToken messages = await ReadAsync(await this.PostAsync(user, "/api/conversation/message/me/query", inBoth), HttpStatusCode.OK);

			Assert.Equal(new String[] { own.ToString() }, conversations["items"].Select(x => (String)x["id"]));
			Assert.Equal(new String[] { own.ToString() }, datasets["items"].Select(x => (String)x["conversation"]["id"]));
			Assert.Equal(new String[] { own.ToString() }, messages["items"].Select(x => (String)x["conversation"]["id"]).Distinct());
		}

		[Fact]
		public async Task Administrator_can_query_the_conversations_of_others_but_not_as_their_own()
		{
			TestUser owner = new TestUser("dg_user");
			TestUser admin = new TestUser("dg_admin");
			Guid id = (Guid)(await this.AddConversationAsync(owner, "Of a user"))["id"];
			await this.SearchInConversationAsync(owner, id);
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"));
			await ReadAsync(await this.PostAsync(owner, $"/api/conversation/dataset/me/{id}/{datasetId}?f=id"), HttpStatusCode.OK);

			JToken conversations = await ReadAsync(await this.PostAsync(admin, "/api/conversation/query", new JObject() { ["ids"] = new JArray(id), ["project"] = Fields("id") }), HttpStatusCode.OK);
			Assert.Equal(id.ToString(), (String)Assert.Single(conversations["items"])["id"]);
			JObject inConversation = new JObject() { ["conversationIds"] = new JArray(id), ["project"] = Fields("id") };
			Assert.Single((await ReadAsync(await this.PostAsync(admin, "/api/conversation/dataset/query", inConversation), HttpStatusCode.OK))["items"]);
			Assert.Equal(2, (await ReadAsync(await this.PostAsync(admin, "/api/conversation/message/query", inConversation), HttpStatusCode.OK))["items"].Count());

			Assert.Empty((await ReadAsync(await this.PostAsync(admin, "/api/conversation/me/query", new JObject() { ["ids"] = new JArray(id), ["project"] = Fields("id") }), HttpStatusCode.OK))["items"]);
			Assert.Empty((await ReadAsync(await this.PostAsync(admin, "/api/conversation/dataset/me/query", inConversation), HttpStatusCode.OK))["items"]);
			Assert.Empty((await ReadAsync(await this.PostAsync(admin, "/api/conversation/message/me/query", inConversation), HttpStatusCode.OK))["items"]);
		}

		[Fact]
		public async Task Owner_can_add_and_remove_a_dataset()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = (Guid)(await this.AddConversationAsync(user, "Conversation"))["id"];
			Guid datasetId = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");
			this.Services.AnswerDatasets((datasetId, "Weather"));

			JToken added = await ReadAsync(await this.PostAsync(user, $"/api/conversation/dataset/me/{id}/{datasetId}?f=id&f=datasets.id&f=datasets.dataset.id"), HttpStatusCode.OK);
			JToken link = Assert.Single(added["datasets"]);
			Assert.Equal(datasetId.ToString(), (String)link["dataset"]["id"]);
			JToken read = await ReadAsync(await this.GetAsync(user, $"/api/conversation/dataset/{(String)link["id"]}?f=id"), HttpStatusCode.OK);
			Assert.Equal((String)link["id"], (String)read["id"]);
			await ReadErrorAsync(await this.GetAsync(new TestUser("dg_user"), $"/api/conversation/dataset/{(String)link["id"]}?f=id"), HttpStatusCode.Forbidden, Forbidden);

			JToken removed = await ReadAsync(await this.DeleteAsync(user, $"/api/conversation/dataset/me/{id}/{datasetId}?f=id&f=datasets.id"), HttpStatusCode.OK);
			Assert.Null(removed["datasets"]);
		}

		[Fact]
		public async Task Saved_list_of_datasets_replaces_the_earlier_one()
		{
			TestUser user = new TestUser("dg_user");
			Guid first = Guid.NewGuid();
			Guid second = Guid.NewGuid();
			this.Services.AnswerDatasets((first, "Weather"), (second, "Rivers"));

			JObject model = new JObject() { ["name"] = "Conversation", ["conversationDatasets"] = new JArray(new JObject() { ["datasetId"] = first }) };
			JToken created = await ReadAsync(await this.PostAsync(user, "/api/conversation/me/persist/deep?f=id&f=eTag", model), HttpStatusCode.OK);
			Guid id = (Guid)created["id"];
			Assert.Equal(new Guid[] { first }, await this.DatasetsAsync(id));

			await ReadAsync(await this.PostAsync(user, "/api/conversation/me/patch/dataset?f=id", WithDatasets(id, created["eTag"], second)), HttpStatusCode.OK);
			Assert.Equal(new Guid[] { second }, await this.DatasetsAsync(id));
		}

		[Fact]
		public async Task Search_is_kept_in_a_new_conversation()
		{
			TestUser user = new TestUser("dg_user");
			this.Services.Answer(HttpMethod.Post, Recommendations, HttpStatusCode.OK, "{\"next_queries\":[\"rain in spring\"]}");
			JObject lookup = new JObject() { ["query"] = "rain", ["project"] = Fields("query"), ["conversationOptions"] = new JObject() { ["autoCreateConversation"] = true } };

			JToken result = await ReadAsync(await this.PostAsync(user, "/api/search/recommend", lookup), HttpStatusCode.OK);

			JObject query = new JObject() { ["conversationIds"] = new JArray((String)result["conversationId"]), ["project"] = Fields("id", "kind", "data") };
			JToken messages = await ReadAsync(await this.PostAsync(user, "/api/conversation/message/me/query", query), HttpStatusCode.OK);
			Assert.Equal(2, messages["items"].Count());
			Assert.Contains("rain in spring", messages["items"].ToString());
		}

		[Fact]
		public async Task Search_cannot_write_to_the_conversation_of_someone_else()
		{
			Guid id = (Guid)(await this.AddConversationAsync(new TestUser("dg_user"), "Conversation"))["id"];
			this.Services.Answer(HttpMethod.Post, Recommendations, HttpStatusCode.OK, "{\"next_queries\":[\"rain in spring\"]}");
			JObject lookup = new JObject() { ["query"] = "rain", ["project"] = Fields("query"), ["conversationOptions"] = new JObject() { ["conversationId"] = id } };

			await ReadErrorAsync(await this.PostAsync(new TestUser("dg_user"), "/api/search/recommend", lookup), HttpStatusCode.Forbidden, Forbidden);

			Assert.False(await this.InDatabaseAsync(db => db.ConversationMessages.AnyAsync(x => x.ConversationId == id)));
		}

		[Fact]
		public async Task Conversation_that_does_not_exist_is_not_found()
		{
			TestUser user = new TestUser("dg_user");
			Guid id = Guid.NewGuid();

			await ReadErrorAsync(await this.GetAsync(user, $"/api/conversation/{id}?f=id"), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.PostAsync(user, "/api/conversation/me/persist?f=id", new JObject() { ["id"] = id, ["name"] = "Name", ["eTag"] = "version" }), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.PostAsync(user, "/api/conversation/me/patch/dataset?f=id", WithDatasets(id, "version")), HttpStatusCode.NotFound, NotFound);
			await ReadErrorAsync(await this.DeleteAsync(user, $"/api/conversation/{id}"), HttpStatusCode.NotFound, NotFound);
		}

		private async Task<JToken> AddConversationAsync(TestUser user, String name)
		{
			return await ReadAsync(await this.PostAsync(user, "/api/conversation/me/persist?f=id&f=eTag", new JObject() { ["name"] = name }), HttpStatusCode.OK);
		}

		private async Task SearchInConversationAsync(TestUser user, Guid conversationId)
		{
			this.Services.Answer(HttpMethod.Post, Recommendations, HttpStatusCode.OK, "{\"next_queries\":[]}");
			JObject lookup = new JObject() { ["query"] = "rain", ["project"] = Fields("query"), ["conversationOptions"] = new JObject() { ["conversationId"] = conversationId } };
			await ReadAsync(await this.PostAsync(user, "/api/search/recommend", lookup), HttpStatusCode.OK);
		}

		private Task<List<Guid>> DatasetsAsync(Guid conversationId)
		{
			return this.InDatabaseAsync(db => db.ConversationDatasets.Where(x => x.ConversationId == conversationId && x.IsActive == IsActive.Active).Select(x => x.DatasetId).ToListAsync());
		}

		private static JObject WithDatasets(Guid id, JToken version, params Guid[] datasetIds)
		{
			return new JObject() { ["id"] = id, ["eTag"] = version, ["conversationDatasets"] = new JArray(datasetIds.Select(x => new JObject() { ["datasetId"] = x })) };
		}
	}
}
