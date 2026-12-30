using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class UserSettingsTests : GatewayTest
	{
		private const String Persist = "/api/user/settings/persist?f=id&f=value&f=eTag";

		public UserSettingsTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Change_based_on_an_outdated_version_is_refused()
		{
			TestUser user = new TestUser("dg_user");
			JToken created = await ReadAsync(await this.PostAsync(user, Persist, Settings(null, "first", null)), HttpStatusCode.OK);
			Guid id = (Guid)created["id"];
			String version = (String)created["eTag"];

			JToken changed = await ReadAsync(await this.PostAsync(user, Persist, Settings(id, "second", version)), HttpStatusCode.OK);
			Assert.Equal("second", (String)changed["value"]);

			await ReadErrorAsync(await this.PostAsync(user, Persist, Settings(id, "third", version)), HttpStatusCode.BadRequest, HashConflict);
			Assert.Equal("second", await this.InDatabaseAsync(db => db.UserSettings.Where(x => x.Id == id).Select(x => x.Value).SingleAsync()));
		}

		[Fact]
		public async Task Version_returned_by_a_save_is_the_one_read_later()
		{
			TestUser user = new TestUser("dg_user");
			JToken saved = await ReadAsync(await this.PostAsync(user, Persist, Settings(null, "dark", null)), HttpStatusCode.OK);
			Guid id = (Guid)saved["id"];

			JToken read = await ReadAsync(await this.GetAsync(user, $"/api/user/settings/id/{id}?f=eTag"), HttpStatusCode.OK);

			Assert.Equal((String)saved["eTag"], (String)read["eTag"]);
		}

		[Fact]
		public async Task Owner_can_read_and_delete_the_settings_by_key()
		{
			TestUser user = new TestUser("dg_user");
			await ReadAsync(await this.PostAsync(user, Persist, Settings(null, "dark", null)), HttpStatusCode.OK);
			await ReadAsync(await this.PostAsync(user, Persist, Settings(null, "large", null, "font")), HttpStatusCode.OK);

			JToken theme = Assert.Single(await ReadAsync(await this.GetAsync(user, "/api/user/settings/key/theme?f=value"), HttpStatusCode.OK));
			Assert.Equal("dark", (String)theme["value"]);

			await ReadAsync(await this.DeleteAsync(user, "/api/user/settings/key/theme"), HttpStatusCode.OK);
			Assert.Empty(await ReadAsync(await this.GetAsync(user, "/api/user/settings/key/theme?f=value"), HttpStatusCode.OK));
			Assert.Single(await ReadAsync(await this.GetAsync(user, "/api/user/settings/key/font?f=value"), HttpStatusCode.OK));
		}

		[Fact]
		public async Task Settings_of_someone_else_cannot_be_read_changed_or_deleted()
		{
			TestUser owner = new TestUser("dg_user");
			TestUser other = new TestUser("dg_user");
			JToken created = await ReadAsync(await this.PostAsync(owner, Persist, Settings(null, "unchanged", null)), HttpStatusCode.OK);
			Guid id = (Guid)created["id"];

			await ReadErrorAsync(await this.GetAsync(other, $"/api/user/settings/id/{id}?f=value"), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.PostAsync(other, Persist, Settings(id, "changed", (String)created["eTag"])), HttpStatusCode.Forbidden, Forbidden);
			await ReadErrorAsync(await this.DeleteAsync(other, $"/api/user/settings/id/{id}"), HttpStatusCode.Forbidden, Forbidden);
			Assert.Empty(await ReadAsync(await this.GetAsync(other, "/api/user/settings/key/theme?f=value"), HttpStatusCode.OK));
			await ReadAsync(await this.DeleteAsync(other, "/api/user/settings/key/theme"), HttpStatusCode.OK);

			JToken unchanged = await ReadAsync(await this.GetAsync(owner, $"/api/user/settings/id/{id}?f=value"), HttpStatusCode.OK);
			Assert.Equal("unchanged", (String)unchanged["value"]);
			await ReadAsync(await this.DeleteAsync(owner, $"/api/user/settings/id/{id}"), HttpStatusCode.OK);
			Assert.False(await this.InDatabaseAsync(db => db.UserSettings.AnyAsync(x => x.Id == id)));
		}

		private static JObject Settings(Guid? id, String value, String version, String key = "theme")
		{
			return new JObject() { ["id"] = id, ["key"] = key, ["value"] = value, ["eTag"] = version };
		}
	}
}
