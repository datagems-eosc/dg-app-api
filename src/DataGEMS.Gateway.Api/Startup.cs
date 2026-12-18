using Cite.Tools.Cipher.Extensions;
using Cite.Tools.Data.Builder.Extensions;
using Cite.Tools.Data.Censor.Extensions;
using Cite.Tools.Data.Deleter.Extensions;
using Cite.Tools.Data.Query.Extensions;
using Cite.Tools.Json;
using Cite.Tools.Logging.Extensions;
using Cite.Tools.Validation.Extensions;
using Cite.WebTools.Cors.Extensions;
using Cite.WebTools.CurrentPrincipal.Extensions;
using Cite.WebTools.FieldSet;
using Cite.WebTools.HostingEnvironment.Extensions;
using Cite.WebTools.Localization.Extensions;
using DataGEMS.Gateway.Api.AccessToken;
using DataGEMS.Gateway.Api.Authorization;
using DataGEMS.Gateway.Api.Cache;
using DataGEMS.Gateway.Api.Exception;
using DataGEMS.Gateway.Api.ForwardedHeaders;
using DataGEMS.Gateway.Api.HealthCheck;
using DataGEMS.Gateway.Api.LogTracking;
using DataGEMS.Gateway.Api.Model;
using DataGEMS.Gateway.Api.OpenApi;
using DataGEMS.Gateway.Api.Transaction;
using DataGEMS.Gateway.App.AccessToken;
using DataGEMS.Gateway.App.Accounting;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Event;
using DataGEMS.Gateway.App.Formatting;
using DataGEMS.Gateway.App.LogTracking;
using DataGEMS.Gateway.App.Service.AAI;
using DataGEMS.Gateway.App.Service.Airflow;
using DataGEMS.Gateway.App.Service.Cipher;
using DataGEMS.Gateway.App.Service.Collection;
using DataGEMS.Gateway.App.Service.Conversation;
using DataGEMS.Gateway.App.Service.CrossDatasetDiscovery;
using DataGEMS.Gateway.App.Service.DataManagement;
using DataGEMS.Gateway.App.Service.DatasetFileManagement;
using DataGEMS.Gateway.App.Service.DatasetLinking;
using DataGEMS.Gateway.App.Service.APGenerator;
using DataGEMS.Gateway.App.Service.DatasetPackaging;
using DataGEMS.Gateway.App.Service.DatasetRecommender;
using DataGEMS.Gateway.App.Service.Discovery;
using DataGEMS.Gateway.App.Service.InDataExploration;
using DataGEMS.Gateway.App.Service.IntentDisambiguation;
using DataGEMS.Gateway.App.Service.QueryRecommender;
using DataGEMS.Gateway.App.Service.Storage;
using DataGEMS.Gateway.App.Service.TaskOrchestrator;
using DataGEMS.Gateway.App.Service.UserFavorite;
using DataGEMS.Gateway.App.Service.UserSettings;
using DataGEMS.Gateway.App.Service.Version;
using DataGEMS.Gateway.App.Service.Vocabulary;
using DataGEMS.Gateway.App.Service.WorkflowProcess;
using Microsoft.EntityFrameworkCore;
using Serilog;
using DataGEMS.Gateway.App.Service.UserProfiler;

namespace DataGEMS.Gateway.Api
{
	public class Startup
	{
		public Startup(IConfiguration configuration, IWebHostEnvironment env)
		{
			this._config = configuration;
			this._env = env;
		}

		private IConfiguration _config { get; }
		private IWebHostEnvironment _env { get; }

		public void ConfigureServices(IServiceCollection services)
		{
			services
				.AddHttpClient() //HttpClient for outgoing http calls
				.ConfigureHttpClientDefaults(httpClientBuilder => httpClientBuilder.ConfigureHttpClient(httpClient => httpClient.Timeout = TimeSpan.FromSeconds(this._config.GetValue<int>("HttpClient:Timeout"))))
				.AddCacheServices(this._config.GetSection("Cache:Provider")) //distributed cache
				.AddCipherServices(this._config.GetSection("Cipher"), this._config.GetSection("CipherProfiles")) //Cipher
				.AddSingleton<JsonHandlingService>() //Json Handling
				.AddErrorThesaurus(this._config.GetSection("ErrorThesaurus")) //Error Thesaurus
				.AddErrorResponse(this._config.GetSection("ErrorResponse")) //Error Response format
				.AddLocalization(options => options.ResourcesPath = this._config.GetSection("Localization:Path").Get<String>()) //Localization
				.AddCurrentPrincipalResolver() //Current principal Resolver
				.AddEventBroker() //Event Broker
				.AddFormattingServices(this._config.GetSection("Formatting:Options"), this._config.GetSection("Formatting:Cache")) //Formatting
				.AddClaimExtractorServices(this._config.GetSection("Idp:Claims")) //Claim Extractor
				.AddAuthenticationServices(this._config.GetSection("Idp:Client")) //Authentication & JWT
				.AddCorsPolicy(this._config.GetSection("CorsPolicy")) //CORS
				.AddForwardedHeadersServices(this._config.GetSection("ForwardedHeaders")) //Forwarded Headers
				.AddAspNetCoreHostingEnvironmentResolver() //Hosting Environment
				.AddLogTrackingServices(this._config.GetSection("Tracking:Correlation"), this._config.GetSection("Tracking:Principal")) //Log tracking services
				.AddPermissionsAndPolicies(this._config.GetSection("Permissions")) //Permissions
				.AddAuthorizationContentResolverServices() //Authorization Content Resolver
				.AddAccountingServices(this._config.GetSection("Accounting")) //Accounting
				.AddAccessTokenServices(); //Access token management services

			services
				.AddCensorsAndFactory(typeof(Cite.Tools.Data.Censor.ICensor), typeof(DataGEMS.Gateway.App.AssemblyHandle)) //Censors
				.AddQueriesAndFactory(typeof(Cite.Tools.Data.Query.IQuery), typeof(DataGEMS.Gateway.App.AssemblyHandle)) //Queries
				.AddBuildersAndFactory(typeof(Cite.Tools.Data.Builder.IBuilder), typeof(DataGEMS.Gateway.App.AssemblyHandle)) //Builders
				.AddTransient<AccountBuilder>() //Account builder
				.AddValidatorsAndFactory(typeof(Cite.Tools.Validation.IValidator), typeof(DataGEMS.Gateway.App.AssemblyHandle), typeof(DataGEMS.Gateway.Api.AssemblyHandle)) //Validators
				.AddDeletersAndFactory(typeof(Cite.Tools.Data.Deleter.IDeleter), typeof(DataGEMS.Gateway.App.AssemblyHandle)) //Deleters
				.AddDbContext<DataGEMS.Gateway.App.Data.AppDbContext>(options => options.UseNpgsql(this._config.GetValue<String>("DB:ConnectionStrings:AppDbContext"))) //DbContext
				.AddScoped<AppTransactionFilter>() //Transaction Filter
			;

			services
				.AddDataManagementServices(this._config.GetSection("DataManagementService")) //Data Management API
				.AddTaskOrchestratorServices(this._config.GetSection("TaskOrchestratorService")) //Task Orchestrator API
				.AddCrossDatasetDiscoveryServices(this._config.GetSection("CrossDatasetDiscoveryService")) //Cross Dataset Discovery API
				.AddCrossDatasetDiscoveryHttpServices(this._config.GetSection("CrossDatasetDiscoveryService")) //Cross Dataset Discovery API - dataset operations
				.AddInDataExplorationServices(this._config.GetSection("InDataExplorationService"))  //In Data Exploration API
				.AddAirflowServices(this._config.GetSection("AirflowService")) //Airflow
				.AddAAIServices(this._config.GetSection("AAIService:Service"), this._config.GetSection("AAIService:Cache")) //AAI Keycloak
				.AddQueryRecommenderServices(this._config.GetSection("QueryRecommenderService")) //Query Recommender API
				.AddDatasetFileManagementServices() //Dataset File Management API
				.AddDatasetLinkingServices(this._config.GetSection("DatasetLinkingService")) //Dataset Linking API
				.AddDatasetRecommenderServices(this._config.GetSection("DatasetRecommenderService")) //Dataset Recommender API
				.AddDatasetPackagingServices(this._config.GetSection("DatasetPackagingService")) //Dataset Packaging API
				.AddWorkflowProcessServices(this._config.GetSection("WorkflowProcess")) //Add Workflow Process Services
				.AddIntentDisambiguationServices(this._config.GetSection("IntentDisambiguationService")) //Intent Disambiguation API
				.AddAPGeneratorServices(this._config.GetSection("APGeneratorService")) //AP Generator API
				.AddUserProfilerServices(this._config.GetSection("UserProfilerService")) //User Profiler API
			;

			services
				.AddScoped<IVersionInfoService, VersionInfoService>()
				.AddUserSettingsServices()
				.AddCollectionServices()
				.AddUserFavoriteServices()
				.AddConversationServices(this._config.GetSection("Conversation"))
				.AddScoped<IConversationDatasetService, ConversationDatasetService>()
				.AddVocabularyServices(this._config.GetSection("Vocabulary:FieldsOfScience"), this._config.GetSection("Vocabulary:License"))
				.AddStorageServices(this._config.GetSection("Storage"))
			;


			HealthCheckConfig healthCheckConfig = this._config.GetSection("HealthCheck").AsHealthCheckConfig();
			services.AddFolderHealthChecks(healthCheckConfig.Folder);
			services.AddMemoryHealthChecks(healthCheckConfig.Memory);
			services.AddDbHealthChecks<DataGEMS.Gateway.App.Data.AppDbContext>();

			//Logging
			Cite.Tools.Logging.LoggingSerializerContractResolver.Instance.Configure((builder) =>
			{
				builder
					.RuntimeScannng(true);
					//.Sensitive(typeof(Cite.Tools.Http.HeaderHints), nameof(Cite.Tools.Http.HeaderHints.BearerAccessToken))
					//.Sensitive(typeof(Cite.Tools.Http.HeaderHints), nameof(Cite.Tools.Http.HeaderHints.BasicAuthenticationToken));
			}, (settings) =>
			{
				settings.Converters.Add(new Cite.Tools.Logging.StringValueEnumConverter());
			});

			//MVC
			services.AddMvcCore(options =>
			{
				options.ModelBinderProviders.Insert(0, new FieldSetModelBinderProvider());
			})
			.AddAuthorization()
			.AddNewtonsoftJson(options =>
			{
				options.SerializerSettings.Culture = System.Globalization.CultureInfo.InvariantCulture;
				options.SerializerSettings.DateTimeZoneHandling = Newtonsoft.Json.DateTimeZoneHandling.Utc;
				options.SerializerSettings.DateFormatHandling = Newtonsoft.Json.DateFormatHandling.IsoDateFormat;
				options.SerializerSettings.NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore;
			})
			.AddApiExplorer() //needed because of Swashbuckle
			//The automatic model state validation of [ApiController] runs before ModelStateValidationFilter and returns its own ProblemDetails body.
			//Suppress it, so that ModelStateValidationFilter reports model state errors in the common error format.
			.ConfigureApiBehaviorOptions(options => options.SuppressModelStateInvalidFilter = true);

			services.AddOpenApiServices(this._config.GetSection("OpenApi"));
		}

		public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
		{
			HealthCheckConfig healthCheckConfig = this._config.GetSection("HealthCheck").AsHealthCheckConfig();

			app
				.UseMiddleware(typeof(LogTrackingCorrelationMiddleware)) //Log Tracking Middleware
				.UseSerilogRequestLogging() //Aggregated request info logging
				.UseForwardedHeaders(this._config.GetSection("ForwardedHeaders")) //Handle Forwarded Requests and preserve caller context
				.UseRequestLocalizationAndConfigure(this._config.GetSection("Localization:SupportedCultures"), this._config.GetSection("Localization:DefaultCulture")) //Request Localization
				.UseCorsPolicy(this._config.GetSection("CorsPolicy")) //CORS
				.UseMiddleware(typeof(ErrorHandlingMiddleware)) //Error Handling
				.UseRouting() //Routing
				.UseAuthentication() //Authentication
				.UseAuthorization() //Authorization
				.UseMiddleware(typeof(LogTrackingPrincipalMiddleware)) //Log Entry Middleware
				.UseMiddleware(typeof(AccessTokenInterceptMiddleware)) //Bearer Authorization AccessToken interception
				.UseMiddleware(typeof(UserSyncMiddleware)) //User sync to store and update request user
				.UseEndpoints(endpoints => //Endpoints
				{
					endpoints.MapControllers();
					if (healthCheckConfig.Endpoint?.IsEnabled ?? false) endpoints.ConfigureHealthCheckEndpoint(healthCheckConfig.Endpoint);
				})
				.ConfigureUseSwagger(this._config.GetSection("OpenApi"), env.EnvironmentName)
				.BootstrapFormattingCacheInvalidationServices() //Formatting
				.BootstrapAAICacheInvalidationServices(); //AAI
		}
	}
}
