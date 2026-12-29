using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Xunit;

namespace DataGEMS.Gateway.Tests.Setup
{
	/// <summary>
	/// Starts the real gateway and its temporary database once for all the tests.
	/// </summary>
	public class GatewayFixture : WebApplicationFactory<DataGEMS.Gateway.Api.Program>, IAsyncLifetime
	{
		private const String VariablePrefix = "DG_GW_";

		private readonly TestDatabase _database = new TestDatabase();
		private readonly String _storage = Path.Combine(Path.GetTempPath(), $"dg-app-api-tests-{Guid.NewGuid()}");

		public SimulatedServices Simulated { get; } = new SimulatedServices();

		public async Task InitializeAsync()
		{
			await this._database.StartAsync();

			//the variables of the developer are removed, so that they can't replace a value of env.Test.json. This changes only the test process
			foreach (String name in Environment.GetEnvironmentVariables().Keys.Cast<String>().Where(x => x.StartsWith(VariablePrefix, StringComparison.OrdinalIgnoreCase)).ToList()) Environment.SetEnvironmentVariable(name, null);
			Environment.SetEnvironmentVariable($"{VariablePrefix}AppConnectionString", this._database.ConnectionString);
			Environment.SetEnvironmentVariable($"{VariablePrefix}MyStorageBasePath", this._storage);
			Environment.SetEnvironmentVariable($"{VariablePrefix}DatasetStagingBasePath", this._storage);
			Environment.SetEnvironmentVariable($"{VariablePrefix}DatasetBasePath", this._storage);
		}

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			builder.UseEnvironment("Test");
			builder.UseContentRoot(AppContext.BaseDirectory);
			builder.ConfigureTestServices(services =>
			{
				services.ConfigureHttpClientDefaults(x => x.ConfigurePrimaryHttpMessageHandler(() => this.Simulated));
				services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
				{
					OpenIdConnectConfiguration configuration = new OpenIdConnectConfiguration() { Issuer = TestUser.Issuer };
					configuration.SigningKeys.Add(TestUser.SigningKey);
					options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
				});
			});
		}

		async Task IAsyncLifetime.DisposeAsync()
		{
			await base.DisposeAsync();
			await this._database.DisposeAsync();
			if (Directory.Exists(this._storage)) Directory.Delete(this._storage, true);
		}
	}

	[CollectionDefinition(Name)]
	public class GatewayCollection : ICollectionFixture<GatewayFixture>
	{
		public const String Name = "gateway";
	}
}
