using DataGEMS.Gateway.Tests.Setup;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DataGEMS.Gateway.Tests
{
	public class SimulatedServicesTests : GatewayTest
	{
		public SimulatedServicesTests(GatewayFixture gateway) : base(gateway) { }

		[Fact]
		public async Task Call_without_an_answer_never_leaves_the_computer()
		{
			await this.InServicesAsync(async services =>
			{
				HttpClient client = services.GetRequiredService<IHttpClientFactory>().CreateClient();
				return await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://service.invalid/"));
			});

			Assert.Equal("GET https://service.invalid/", Assert.Single(this.Services.Unexpected).ToString());
			this.Services.Unexpected.Clear();
		}
	}
}
