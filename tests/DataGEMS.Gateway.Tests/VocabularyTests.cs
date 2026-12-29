using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class VocabularyTests : GatewayTest
	{
		public VocabularyTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task User_without_a_role_can_read_the_vocabularies()
		{
			TestUser user = new TestUser();

			Assert.NotEmpty(await ReadAsync(await this.GetAsync(user, "/api/vocabulary/fields-of-science"), HttpStatusCode.OK));
			Assert.NotEmpty(await ReadAsync(await this.GetAsync(user, "/api/vocabulary/license"), HttpStatusCode.OK));
		}

		[Fact]
		public async Task Version_of_the_database_is_public()
		{
			JToken versions = await ReadAsync(await this.GetAsync((String)null, "/api/version-info/current"), HttpStatusCode.OK);

			Assert.Contains("DataGEMS.Gateway.db", versions.ToString());
		}
	}
}
