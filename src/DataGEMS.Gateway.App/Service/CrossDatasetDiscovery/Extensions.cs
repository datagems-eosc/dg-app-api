using Cite.Tools.Configuration.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery
{
	public static class Extensions
	{
		public static IServiceCollection AddCrossDatasetDiscoveryHttpServices(this IServiceCollection services, IConfigurationSection crossDatasetDiscoveryConfigurationSection)
		{
			services.ConfigurePOCO<CrossDatasetDiscoveryHttpConfig>(crossDatasetDiscoveryConfigurationSection);

			services.AddScoped<ICrossDatasetDiscoveryService, CrossDatasetDiscoveryHttpService>();

			return services;
		}
	}
}
