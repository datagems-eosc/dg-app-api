using DataGEMS.Gateway.Tests.Setup;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class UserSettingsTests : GatewayTest
	{
		private const int HashConflict = 107;
		private const String Persist = "/api/user/settings/persist?f=id&f=value&f=eTag";

		public UserSettingsTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Change_based_on_an_outdated_version_is_refused()
		{
			TestUser user = new TestUser("dg_user");
			JToken created = await ReadAsync(await this.PostAsync(user, Persist, Settings(null, "first", null)), HttpStatusCode.OK);
			Guid id = (Guid)created["id"];
			//the version is based on the time of the last change, so move that back instead of waiting
			await this.InDatabaseAsync(db => db.UserSettings.Where(x => x.Id == id).ExecuteUpdateAsync(x => x.SetProperty(y => y.UpdatedAt, DateTime.UtcNow.AddHours(-1))));
			JToken read = await ReadAsync(await this.GetAsync(user, $"/api/user/settings/id/{id}?f=eTag"), HttpStatusCode.OK);
			String version = (String)read["eTag"];

			JToken changed = await ReadAsync(await this.PostAsync(user, Persist, Settings(id, "second", version)), HttpStatusCode.OK);
			Assert.Equal("second", (String)changed["value"]);

			await ReadErrorAsync(await this.PostAsync(user, Persist, Settings(id, "third", version)), HttpStatusCode.BadRequest, HashConflict);
			Assert.Equal("second", await this.InDatabaseAsync(db => db.UserSettings.Where(x => x.Id == id).Select(x => x.Value).SingleAsync()));
		}

		private static JObject Settings(Guid? id, String value, String version)
		{
			return new JObject() { ["id"] = id, ["key"] = "theme", ["value"] = value, ["eTag"] = version };
		}
	}
}
