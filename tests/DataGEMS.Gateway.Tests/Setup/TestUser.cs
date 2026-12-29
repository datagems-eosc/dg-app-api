using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace DataGEMS.Gateway.Tests.Setup
{
	public class TestUser
	{
		public static readonly String Issuer = TestConfiguration.Resolve("%{IdpAuthority}%");
		public const String Audience = "dg-app-api";
		public static readonly SecurityKey SigningKey = NewKey();

		public String Subject { get; } = Guid.NewGuid().ToString();
		public String[] Roles { get; }

		public TestUser(params String[] roles)
		{
			this.Roles = roles;
		}

		public static SecurityKey NewKey()
		{
			//the same key id for all keys, so that a token signed with another key is refused for its signature
			return new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test" };
		}

		public String Token(SecurityKey key = null, String issuer = null, String audience = Audience, TimeSpan? expiresIn = null)
		{
			DateTime expires = DateTime.UtcNow.Add(expiresIn ?? TimeSpan.FromMinutes(10));
			SecurityTokenDescriptor descriptor = new SecurityTokenDescriptor()
			{
				Issuer = issuer ?? Issuer,
				Audience = audience,
				IssuedAt = expires.AddHours(-1),
				NotBefore = expires.AddHours(-1),
				Expires = expires,
				SigningCredentials = new SigningCredentials(key ?? SigningKey, SecurityAlgorithms.RsaSha256),
				Claims = new Dictionary<String, Object>()
				{
					{ "sub", this.Subject },
					{ "name", "Test User" },
					{ "email", $"{this.Subject}@test.invalid" },
					{ "realm_access", new Dictionary<String, Object>() { { "roles", this.Roles } } }
				}
			};
			return new JsonWebTokenHandler().CreateToken(descriptor);
		}
	}
}
