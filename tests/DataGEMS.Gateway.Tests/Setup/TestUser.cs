using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace DataGEMS.Gateway.Tests.Setup
{
	/// <summary>
	/// An invented user who sends requests to the gateway. Make a new one in every test, because the gateway keeps users and caches their grants.
	/// </summary>
	public class TestUser
	{
		public static readonly String Issuer = TestConfiguration.Resolve("%{IdpAuthority}%");
		public const String Audience = "dg-app-api";
		public static readonly SecurityKey SigningKey = NewKey();

		/// <summary>
		/// The id of the user in Keycloak, new for each user. The gateway has another id for them: see RegisterAsync of <see cref="GatewayTest"/>.
		/// </summary>
		public String Subject { get; } = Guid.NewGuid().ToString();
		public String[] Roles { get; }

		/// <summary>
		/// Makes a user with these roles in the whole platform. Access to one dataset or collection is given with <see cref="SimulatedKeycloak"/> instead.
		/// </summary>
		/// <param name="roles">Such as dg_user or dg_admin. None makes a user who is signed in but has no role</param>
		public TestUser(params String[] roles)
		{
			this.Roles = roles;
		}

		/// <summary>
		/// Makes a key that the gateway doesn't trust, for a token with a wrong signature: user.Token(key: TestUser.NewKey()).
		/// </summary>
		public static SecurityKey NewKey()
		{
			//the same key id for all keys, so that a token signed with another key is refused for its signature
			return new RsaSecurityKey(RSA.Create(2048)) { KeyId = "test" };
		}

		/// <summary>
		/// Makes a signed token of the user. GetAsync and the others do this for a user, so call it only to test the token itself. Without parameters the token is valid.
		/// </summary>
		/// <param name="key">The key that signs it, or null for the one that the gateway trusts</param>
		/// <param name="issuer">Who issued it, or null for the identity provider of the gateway</param>
		/// <param name="audience">The service that it is meant for</param>
		/// <param name="expiresIn">The time until it expires, 10 minutes if null. A negative time makes an expired token</param>
		/// <example>await this.GetAsync(user.Token(expiresIn: TimeSpan.FromMinutes(-1)), url)</example>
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
