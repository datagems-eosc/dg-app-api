using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class UserFavoriteTests : GatewayTest
	{
		private const int NotFound = 113;
		private const String Url = "/api/user/settings/favorites/dataset";

		public UserFavoriteTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task User_can_add_read_and_delete_a_favorite()
		{
			TestUser user = new TestUser("dg_user");
			Guid datasetId = Guid.NewGuid();
			this.Keycloak.GrantDataset(user, datasetId, "dg_ds-browse");
			this.Services.AnswerDatasets((datasetId, "Weather"));

			String id = await this.AddAsync(user, datasetId);
			Assert.Equal(id, await this.AddAsync(user, datasetId));
			JToken favorite = Assert.Single(await ReadAsync(await this.GetAsync(user, $"{Url}?f=id&f=dataset.id&f=dataset.name"), HttpStatusCode.OK));
			Assert.Equal(id, (String)favorite["id"]);
			Assert.Equal("Weather", (String)favorite["dataset"]["name"]);

			await ReadAsync(await this.DeleteAsync(user, $"{Url}/{id}"), HttpStatusCode.OK);
			Assert.Empty(await ReadAsync(await this.GetAsync(user, $"{Url}?f=id"), HttpStatusCode.OK));
		}

		[Fact]
		public async Task Favorites_of_someone_else_are_not_returned_and_cannot_be_deleted()
		{
			TestUser owner = new TestUser("dg_user");
			TestUser other = new TestUser("dg_user");
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerDatasets((datasetId, "Weather"));
			String id = await this.AddAsync(owner, datasetId);

			Assert.Empty(await ReadAsync(await this.GetAsync(other, $"{Url}?f=id"), HttpStatusCode.OK));
			await ReadErrorAsync(await this.DeleteAsync(other, $"{Url}/{id}"), HttpStatusCode.NotFound, NotFound);

			Assert.Single(await ReadAsync(await this.GetAsync(owner, $"{Url}?f=id"), HttpStatusCode.OK));
		}

		[Fact]
		public async Task Dataset_that_the_user_cannot_see_is_not_added()
		{
			TestUser user = new TestUser("dg_user");
			Guid datasetId = Guid.NewGuid();
			this.Services.AnswerDatasets();

			await ReadErrorAsync(await this.PostAsync(user, $"{Url}/persist?f=id", new JObject() { ["datasetId"] = datasetId }), HttpStatusCode.NotFound, NotFound);

			Assert.False(await this.InDatabaseAsync(db => db.UserFavorites.AnyAsync(x => x.DatasetId == datasetId)));
		}

		private async Task<String> AddAsync(TestUser user, Guid datasetId)
		{
			return (String)(await ReadAsync(await this.PostAsync(user, $"{Url}/persist?f=id", new JObject() { ["datasetId"] = datasetId }), HttpStatusCode.OK))["id"];
		}
	}
}
