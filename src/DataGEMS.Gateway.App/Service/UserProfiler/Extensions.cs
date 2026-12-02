using Cite.Tools.Configuration.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DataGEMS.Gateway.App.Service.UserProfiler;

public static class Extensions
{
	public static IServiceCollection AddUserProfilerServices(this IServiceCollection services, IConfigurationSection userProfilerConfigurationSection)
	{
		services.ConfigurePOCO<UserProfilerHttpConfig>(userProfilerConfigurationSection);

		services.AddScoped<IUserProfilerService, UserProfilerHttpService>();

		return services;
	}
}
