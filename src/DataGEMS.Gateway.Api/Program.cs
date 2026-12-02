using Cite.Tools.Configuration.Extensions;
using Cite.Tools.Configuration.Substitution;
using Serilog;

namespace DataGEMS.Gateway.Api
{
	public class Program
	{
		public static void Main(string[] args)
		{
			CreateWebHostBuilder(args).Build().Run();
		}

		public static IHostBuilder CreateWebHostBuilder(string[] args) =>
			Host.CreateDefaultBuilder(args)
				.ConfigureWebHostDefaults(webHostBuilder =>
					webHostBuilder.ConfigureAppConfiguration((hostingContext, config) =>
					{
						IWebHostEnvironment env = hostingContext.HostingEnvironment;
						String sharedConfigPath = Path.Combine(env.ContentRootPath, "..", "Configuration");
						config
							//accounting
							.AddJsonFileInPaths("accounting.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("accounting.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"accounting.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//cache
							.AddJsonFileInPaths("cache.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("cache.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"cache.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//cipher
							.AddJsonFileInPaths("cipher.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("cipher.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"cipher.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//conversation
							.AddJsonFileInPaths("conversation.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("conversation.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"conversation.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//cors
							.AddJsonFileInPaths("cors.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("cors.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"cors.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//db
							.AddJsonFileInPaths("db.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("db.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"db.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//env
							.AddJsonFileInPaths("env.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("env.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"env.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//errors
							.AddJsonFileInPaths("errors.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("errors.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"errors.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//formatting
							.AddJsonFileInPaths("formatting.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"formatting.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"formatting.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//forwarded headers
							.AddJsonFileInPaths("forwarded-headers.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"forwarded-headers.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"forwarded-headers.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//health checks
							.AddJsonFileInPaths("health-check.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"health-check.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"health-check.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//http client
							.AddJsonFileInPaths("http-client.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("http-client.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"http-client.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//idp claims
							.AddJsonFileInPaths("idp.claims.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("idp.claims.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"idp.claims.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//idp client
							.AddJsonFileInPaths("idp.client.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("idp.client.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"idp.client.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//localization
							.AddJsonFileInPaths("localization.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("localization.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"localization.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//logging
							.AddJsonFileInPaths("logging.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("logging.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"logging.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//log tracking
							.AddJsonFileInPaths("log-tracking.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("log-tracking.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"log-tracking.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//open api
							.AddJsonFileInPaths("open-api.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("open-api.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"open-api.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//permissions
							.AddJsonFileInPaths("permissions.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("permissions.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"permissions.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service aai
							.AddJsonFileInPaths("service-aai.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-aai.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-aai.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service airflow
							.AddJsonFileInPaths("service-airflow.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-airflow.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-airflow.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service ap generator
							.AddJsonFileInPaths("service-ap-generator.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-ap-generator.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-ap-generator.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service cross dataset discovery
							.AddJsonFileInPaths("service-cross-dataset-discovery.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-cross-dataset-discovery.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-cross-dataset-discovery.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service data management
							.AddJsonFileInPaths("service-data-management.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-data-management.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-data-management.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service dataset linking
							.AddJsonFileInPaths("service-dataset-linking.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-dataset-linking.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-dataset-linking.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service dataset packaging
							.AddJsonFileInPaths("service-dataset-packaging.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-dataset-packaging.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-dataset-packaging.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service dataset recommender
							.AddJsonFileInPaths("service-dataset-recommender.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-dataset-recommender.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-dataset-recommender.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service in data exploration
							.AddJsonFileInPaths("service-in-data-exploration.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-in-data-exploration.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-in-data-exploration.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//service intent disambiguation
							.AddJsonFileInPaths("service-intent-disambiguation.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-intent-disambiguation.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-intent-disambiguation.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							// service query recommender
							.AddJsonFileInPaths("service-query-recommender.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-query-recommender.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-query-recommender.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							// service task orchestrator
							.AddJsonFileInPaths("service-task-orchestrator.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-task-orchestrator.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-task-orchestrator.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							// service user profiler
							.AddJsonFileInPaths("service-user-profiler.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("service-user-profiler.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"service-user-profiler.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//storage
							.AddJsonFileInPaths("storage.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("storage.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"storage.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//vocabulary
							.AddJsonFileInPaths("vocabulary.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("vocabulary.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"vocabulary.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							//workflow process
							.AddJsonFileInPaths("workflow-process.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths("workflow-process.override.json", sharedConfigPath, "Configuration")
							.AddJsonFileInPaths($"workflow-process.{env.EnvironmentName}.json", sharedConfigPath, "Configuration")
							;
						config.AddEnvironmentVariables("DG_GW_");
						config.EnableSubstitutions("%{", "}%");
					})
					.UseStartup<Startup>()
				)
				//Configure Serilog Logging from the configuration settings section
				.UseSerilog((hostingContext, loggerConfiguration) => loggerConfiguration.ReadFrom.Configuration(hostingContext.Configuration));
	}
}
