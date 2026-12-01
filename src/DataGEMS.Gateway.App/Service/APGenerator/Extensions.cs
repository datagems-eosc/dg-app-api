using Cite.Tools.Configuration.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DataGEMS.Gateway.App.Service.APGenerator
{
	public static class Extensions
	{
		public static IServiceCollection AddAPGeneratorServices(this IServiceCollection services, IConfigurationSection apGeneratorConfigurationSection)
		{
			services.ConfigurePOCO<APGeneratorHttpConfig>(apGeneratorConfigurationSection);

			services.AddScoped<IAPGeneratorService, APGeneratorHttpService>();

			return services;
		}
	}
}
