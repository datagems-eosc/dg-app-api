using DataGEMS.Gateway.Tests.Setup;
using Newtonsoft.Json.Linq;
using System.Net;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class AuthenticationTests : GatewayTest
	{
		private const String Url = "/api/principal/me";
		private const int Unauthorized = 114;

		public AuthenticationTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Valid_token_is_accepted()
		{
			TestUser user = new TestUser("dg_user");

			JToken me = await ReadAsync(await this.GetAsync(user, Url), HttpStatusCode.OK);

			Assert.True((bool)me["isAuthenticated"]);
			Assert.Equal(user.Subject, (String)me["principal"]["subject"]);
		}

		[Fact]
		public async Task Missing_token_is_refused()
		{
			await ReadErrorAsync(await this.GetAsync((String)null, Url), HttpStatusCode.Unauthorized, Unauthorized);
		}

		[Fact]
		public async Task Expired_token_is_refused()
		{
			String token = new TestUser("dg_user").Token(expiresIn: TimeSpan.FromMinutes(-1));

			await ReadErrorAsync(await this.GetAsync(token, Url), HttpStatusCode.Unauthorized, Unauthorized);
		}

		[Fact]
		public async Task Token_signed_with_another_key_is_refused()
		{
			String token = new TestUser("dg_user").Token(key: TestUser.NewKey());

			await ReadErrorAsync(await this.GetAsync(token, Url), HttpStatusCode.Unauthorized, Unauthorized);
		}

		[Fact]
		public async Task Token_for_another_audience_is_refused()
		{
			String token = new TestUser("dg_user").Token(audience: "another-service");

			await ReadErrorAsync(await this.GetAsync(token, Url), HttpStatusCode.Unauthorized, Unauthorized);
		}

		[Fact]
		public async Task Token_of_another_issuer_is_refused()
		{
			String token = new TestUser("dg_user").Token(issuer: "https://another-idp.invalid/");

			await ReadErrorAsync(await this.GetAsync(token, Url), HttpStatusCode.Unauthorized, Unauthorized);
		}
	}
}
