using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Json;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.AccessToken;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.Data;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Event;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.LogTracking;
using DataGEMS.Gateway.App.Model;
using DataGEMS.Gateway.App.Model.Builder;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.APGenerator;
using DataGEMS.Gateway.App.Service.CrossDatasetDiscovery.Model;
using DataGEMS.Gateway.App.Service.TaskOrchestrator.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Net.Http.Headers;
using System.Text;

namespace DataGEMS.Gateway.App.Service.TaskOrchestrator
{
	public class TaskOrchestratorService : ITaskOrchestratorService
	{
		private readonly IAccessTokenService _accessTokenService;
		private readonly IHttpClientFactory _httpClientFactory;
		private readonly TaskOrchestratorHttpConfig _config;
		private readonly LogTrackingCorrelationConfig _logTrackingCorrelationConfig;
		private readonly LogCorrelationScope _logCorrelationScope;
		private readonly ILogger<TaskOrchestratorService> _logger;
		private readonly RequestTokenIntercepted _requestAccessToken;
		private readonly QueryFactory _queryFactory;
		private readonly ErrorThesaurus _errors;
		private readonly JsonHandlingService _jsonHandlingService;
		private readonly BuilderFactory _builderFactory;
		private readonly AnalyticalPatternTemplates _analyticalPatternTemplates;
		private readonly IAuthorizationContentResolver _authorizationContentResolver;
		private readonly Data.AppDbContext _dbContext;
		private readonly EventBroker _eventBroker;
		private readonly IAuthorizationService _authorizationService;
		private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;
		private readonly IAPGeneratorService _apGeneratorService;

		public TaskOrchestratorService(IAccessTokenService accessTokenService,
		IHttpClientFactory httpClientFactory,
		TaskOrchestratorHttpConfig config,
		LogTrackingCorrelationConfig logTrackingCorrelationConfig,
		LogCorrelationScope logCorrelationScope,
		ILogger<TaskOrchestratorService> logger,
		RequestTokenIntercepted requestAccessToken,
		QueryFactory queryFactory,
		ErrorThesaurus errors,
		JsonHandlingService jsonHandlingService,
		BuilderFactory builderFactory,
		AnalyticalPatternTemplates analyticalPatternTemplates,
		IAuthorizationContentResolver authorizationContentResolver,
		Data.AppDbContext dbContext,
		EventBroker eventBroker,
		IAuthorizationService authorizationService,
		IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
		IAPGeneratorService apGeneratorService)
		{
			this._accessTokenService = accessTokenService;
			this._httpClientFactory = httpClientFactory;
			this._config = config;
			this._logTrackingCorrelationConfig = logTrackingCorrelationConfig;
			this._logCorrelationScope = logCorrelationScope;
			this._logger = logger;
			this._queryFactory = queryFactory;
			this._errors = errors;
			this._jsonHandlingService = jsonHandlingService;
			this._builderFactory = builderFactory;
			this._requestAccessToken = requestAccessToken;
			this._analyticalPatternTemplates = analyticalPatternTemplates;
			this._authorizationContentResolver = authorizationContentResolver;
			this._dbContext = dbContext;
			this._eventBroker = eventBroker;
			this._authorizationService = authorizationService;
			this._localizer = localizer;
			this._apGeneratorService = apGeneratorService;
		}

		public async Task<DocumentKeywordSearchResult> DocumentKeywordSearchAsync(GenericDocumentKeywordSearch search, IFieldSet fields = null)
		{
			if (!await this._authorizationContentResolver.HasPermission(Permission.PowerSearchDataset))
			{
				List<Guid> datasetIds = await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.PowerSearchDataset);
				if (search.DatasetId != null && !datasetIds.Contains(search.DatasetId.Value)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}
			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			AnalyticalPattern apRequest = await this._apGeneratorService.DocumentKeywordSearchAsync(search, fields);
			string apRequestJson = this._jsonHandlingService.ToJsonSafe(apRequest);
			string requestUrl = $"{this._config.BaseUrl}{this._config.GenericDocumentKeywordSearchEndpoint}";
			this._logger.Debug("Sending request to {url} with body {body}", requestUrl, apRequestJson);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl)
			{
				Content = new StringContent(apRequestJson, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);
			string content = await this.SendRequest(httpRequest);
			return this._jsonHandlingService.FromJsonSafe<DocumentKeywordSearchResult>(content);
		}

		public async Task<AdHocQuery> AdHocQueryAsync(AdHocQueryEvaluate evaluate, IFieldSet fields = null)
		{
			//the query must address at least one dataset, and the PowerSearchDataset permission must be held on every one of them
			List<Guid?> requestedDatasetIds = evaluate.Arguments?.Select(x => x.DatasetId).Distinct().ToList() ?? [];
			if (requestedDatasetIds.Count == 0 || requestedDatasetIds.Any(x => !x.HasValue || x.Value == Guid.Empty)) throw new DGValidationException(this._errors.ModelValidation.Code, nameof(AdHocQueryEvaluateArgument.DatasetId), this._localizer["validation_required", nameof(AdHocQueryEvaluateArgument.DatasetId)]);
			if (!await this._authorizationContentResolver.HasPermission(Permission.PowerSearchDataset))
			{
				HashSet<Guid> allowedDatasetIds = (await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.PowerSearchDataset)).ToHashSet();
				if (requestedDatasetIds.Any(x => !allowedDatasetIds.Contains(x.Value))) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}

			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			var apRequest = new
			{
				ap = BuildAdHocAnalyticalPattern(evaluate, await this.CurrentUserNodeId())
			};
			string apRequestJson = JsonConvert.SerializeObject(apRequest, new JsonSerializerSettings
			{
				NullValueHandling = NullValueHandling.Ignore,
			});
			string requestUrl = $"{this._config.BaseUrl}{this._config.AdHocQueryEndpoint}";
			this._logger.Debug("Sending request to {url} with body {body}", requestUrl, apRequestJson);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl)
			{
				Content = new StringContent(apRequestJson, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);
			string content = await this.SendRequest(httpRequest);
			DateTime now = DateTime.UtcNow;

			Guid userId = (await this._authorizationContentResolver.CurrentUserId()).Value;

			AdHocQueryResult data = new AdHocQueryResult
			{
				Id = Guid.NewGuid(),
				AnalyticalPattern = content,
				UserId = userId,
				IsActive = IsActive.Active,
				CreatedAt = now,
				UpdatedAt = now,
			};

			this._dbContext.Add(data);
			await _dbContext.SaveChangesAsync();

			this._eventBroker.EmitAdHocQueryResultTouched(data.Id);

			App.Model.AdHocQuery model = await _builderFactory.Builder<App.Model.Builder.AdHocQueryBuilder>().Build(FieldSet.Build(fields, nameof(App.Model.AdHocQuery.Id)).Ensure(nameof(App.Model.AdHocQuery.Id)), data);
			return model;
		}

		public async Task<string> AdHocQueryPreviewAsync(Guid adHocId, int lines)
		{
			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			AdHocQueryResult data = await this._dbContext.AdHocQueryResults.Where(x => (x.Id == adHocId) && x.UserId == userId && x.IsActive == IsActive.Active).FirstOrDefaultAsync();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", adHocId, nameof(AdHocQueryResult)]);
			String subjectId = await this._authorizationContentResolver.SubjectIdOfUserId(data.UserId);
			await this._authorizationService.AuthorizeOwnerForce(!String.IsNullOrEmpty(subjectId) ? new OwnedResource(subjectId) : null);

			AnalyticalPattern ap = JsonConvert.DeserializeObject<AdHocQueryTaskOrchestratorResponse>(data.AnalyticalPattern)?.AnalyticalPattern;
			AnalyticalPatternNode datasetNode = ap?.Nodes?.FirstOrDefault(x => x.Labels.Contains("sc:Dataset") && x.Properties != null && x.Properties.ContainsKey("archivedAt"));
			if (datasetNode == null) throw new DGNotFoundException(this._localizer["general_notFound", "sc:Dataset", nameof(AnalyticalPatternNode)]);

			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			string requestUrl = $"{this._config.BaseUrl}{this._config.AdHocQueryPreviewEndpoint}".Replace("{id}", datasetNode.Id.ToString()).Replace("{lines}", lines.ToString());
			this._logger.Debug("Sending request to {url}", requestUrl);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);
			string content = await this.SendRequest(httpRequest);
			return content;
		}

		public async Task<IEnumerable<CrossDatasetDiscoveryResult>> CrossDatasetDiscoverySearch(Model.CrossDatasetDiscoveryRequest request)
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			Guid userId = await this.CurrentUserNodeId();
			string escapedQuery = JsonConvert.ToString(request.Query ?? String.Empty)[1..^1];
			string apRequest = this._analyticalPatternTemplates.CrossDatasetDiscoveryLookup
				.Replace("{{ap_node_id}}", Guid.NewGuid().ToString())
				.Replace("{{op_node_id}}", Guid.NewGuid().ToString())
				.Replace("{{file_obj_node_id}}", Guid.NewGuid().ToString())
				.Replace("{{task_node_id}}", Guid.NewGuid().ToString())
				.Replace("{{user_node_id}}", userId.ToString())
				.Replace("{{start_time}}", DateTime.UtcNow.ToString("O"))
				.Replace("{{k}}", request.ResultCount.ToString())
				.Replace("{{query}}", escapedQuery);
			string requestUrl = $"{this._config.BaseUrl}{this._config.CrossDatasetDiscoverySearchEndpoint}";
			this._logger.Debug("Sending request to {url} with body {body}", requestUrl, apRequest);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl)
			{
				Content = new StringContent(apRequest, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			JObject json = JObject.Parse(content);
			return json["content"]?["metadata"]?["results"]?.ToObject<IEnumerable<CrossDatasetDiscoveryResult>>();
		}

		public async Task<List<Guid>> DatasetRecommendationAsync(Guid seedDatasetId, int n = 2)
		{
			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			if (!await this._authorizationContentResolver.HasPermission(Permission.CanRecommend))
			{
				List<Guid> datasetIds = await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.CanRecommend);
				if (datasetIds == null || !datasetIds.Contains(seedDatasetId)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}

			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			string requestUrl = $"{this._config.BaseUrl}{this._config.DatasetRecommendationEndpoint}";
			string requestBody = this._jsonHandlingService.ToJsonSafe(new
			{
				ap = BuildDatasetRecommendationAnalyticalPattern(seedDatasetId, n, await this.CurrentUserNodeId())
			});
			this._logger.Debug("Sending request to {url} with request body {body}", requestUrl, requestBody);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl)
			{
				Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);
			string content = await this.SendRequest(httpRequest);
			DatasetRecommendationResponse datasetRecommendationResponse = this._jsonHandlingService.FromJsonSafe<DatasetRecommendationResponse>(content);
			return ExtractRankedRecommendations(datasetRecommendationResponse.Content?.AnalyticalPattern, seedDatasetId);
		}

		private static List<Guid> ExtractRankedRecommendations(AnalyticalPattern ap, Guid seedDatasetId)
		{
			if (ap?.Nodes == null) return null;
			HashSet<Guid> datasetNodeIds = ap.Nodes.Where(x => x.HasLabel(AnalyticalPatternLabels.Node.Dataset) && x.Id != seedDatasetId).Select(x => x.Id).ToHashSet();
			List<Guid> ranked = (ap.Edges ?? [])
				.Where(x => x.HasLabel("output") && datasetNodeIds.Contains(x.To))
				.Select((x, index) => new
				{
					x.To,
					Rank = x.Properties != null && x.Properties.TryGetValue("rank", out object rank) ? AnalyticalPatternExtensions.AsLong(rank) : null,
					Index = index
				})
				.OrderBy(x => x.Rank.HasValue ? 0 : 1)
				.ThenBy(x => x.Rank ?? long.MaxValue)
				.ThenBy(x => x.Index)
				.Select(x => x.To)
				.Distinct()
				.ToList();
			if (ranked.Count > 0) return ranked;
			return ap.Nodes.Where(x => datasetNodeIds.Contains(x.Id)).Select(x => x.Id).Distinct().ToList();
		}

		public async Task<QueryDisambiguationViewModel> QueryDisambiguationAsync(DisambiguationInfo info, IFieldSet fields = null)
		{
			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			if (!await this._authorizationContentResolver.HasPermission(Permission.CanDisambiguate))
			{
				List<Guid> datasetIds = await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.CanDisambiguate);
				if (datasetIds == null || info.DatasetIds.Any(x => !datasetIds.Contains(x))) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}

			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			string requestUrl = $"{this._config.BaseUrl}{this._config.DatasetDisambiguationEndpoint}";
			string requestBody = this._jsonHandlingService.ToJsonSafe(new
			{
				ap = BuildDatasetDisambiguationAnalyticalPattern(info.DatasetIds, info.Query, await this.CurrentUserNodeId())
			});
			this._logger.Debug("Sending request to {url} with request body {body}", requestUrl, requestBody);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl)
			{
				Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);
			string content = await this.SendRequest(httpRequest);
			QueryDisambiguationResponse response = this._jsonHandlingService.FromJsonSafe<QueryDisambiguationResponse>(content);
			QueryDisambiguation queryDisambiguation = new QueryDisambiguation
			{
				Results = response.AnalyticalPattern.Nodes?.Where(x => x.Labels.Contains("ResultType")).Select(x => x.Properties?["suggested_query"]?.ToString()).Where(x => !string.IsNullOrEmpty(x)).ToList(),
				Metadata = response.Metadata,
			};
			App.Model.QueryDisambiguationViewModel model = await _builderFactory.Builder<App.Model.Builder.QueryDisambiguationBuilder>()
				.Build(FieldSet.Build(fields, nameof(App.Model.QueryDisambiguation.Results)).Ensure(nameof(App.Model.QueryDisambiguation.Results)), queryDisambiguation);
			return model;
		}

		public async Task<Dataset> UpdateDatasetAsync(DatasetPersist model, IFieldSet fields = null)
		{
			Guid? userId = await this._authorizationContentResolver.CurrentUserId();
			if (!userId.HasValue) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			if (!await this._authorizationContentResolver.HasPermission(Permission.EditDataset))
			{
				List<Guid> datasetIds = await this._authorizationContentResolver.EffectiveContextAffiliatedDatasets(Permission.EditDataset);
				if (datasetIds == null || !datasetIds.Contains(model.Id.Value)) throw new DGForbiddenException(this._errors.Forbidden.Code, this._errors.Forbidden.Message);
			}

			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);
			string requestUrl = $"{this._config.BaseUrl}{this._config.DatasetUpdateEndpoint}";
			string requestBody = this._jsonHandlingService.ToJsonSafe(new
			{
				ap = BuildDatasetUpdateAnalyticalPattern(model, await this.CurrentUserNodeId())
			});
			this._logger.Debug("Sending request to {url} with request body {body}", requestUrl, requestBody);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Put, requestUrl)
			{
				Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);
			_ = await this.SendRequest(httpRequest);

			DatasetHttpQuery query = this._queryFactory.Query<DatasetHttpQuery>().Ids(model.Id.Value);
			App.Service.DataManagement.Model.Dataset data = ((await query.CollectAsync()))?.Items.FirstOrDefault();
			if (data == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.Dataset)]);
			App.Model.Dataset returnModel = await this._builderFactory.Builder<DatasetBuilder>().Authorize(AuthorizationFlags.Any).Build(fields, data);
			if (returnModel == null) throw new DGNotFoundException(this._localizer["general_notFound", model.Id.Value, nameof(App.Model.Dataset)]);
			return returnModel;
		}

		private async Task<Guid> CurrentUserNodeId()
		{
			return await this._authorizationContentResolver.SubjectIdOfCurrentUserAsGuid()
				?? throw new DGApplicationException(this._errors.UserIdNotFound.Code, this._errors.UserIdNotFound.Message);
		}

		private async Task<string> SendRequest(HttpRequestMessage request)
		{
			HttpResponseMessage response = null;
			try
			{
				var chosenClient = this._httpClientFactory.CreateClient();
				response = await chosenClient.SendAsync(request);
				this._logger.Debug("Received response with status code {statusCode}", response?.StatusCode);
			}
			catch (System.Exception ex)
			{
				this._logger.Error(ex, $"could not complete the request. response was {response?.StatusCode}");
				throw new DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.TaskOrchestrator, this._logCorrelationScope.CorrelationId);
			}

			try { response.EnsureSuccessStatusCode(); }
			catch (System.Exception ex)
			{
				String errorPayload = null;
				try { errorPayload = await response.Content.ReadAsStringAsync(); } catch (System.Exception) { }
				this._logger.Error(ex, "non successful response. StatusCode was {statusCode} and Payload {errorPayload}", response?.StatusCode, errorPayload);
				throw new Exception.DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.TaskOrchestrator, this._logCorrelationScope.CorrelationId, errorPayload);
			}
			String content = await response.Content.ReadAsStringAsync();
			this._logger.Debug("Response content: {content}", content);
			return content;
		}

		private static AnalyticalPattern BuildDatasetDisambiguationAnalyticalPattern(List<Guid> datasetIds, string query, Guid userNodeId)
		{
			DateTime now = DateTime.UtcNow;
			AnalyticalPatternNode userNode = new AnalyticalPatternNode
			{
				Id = userNodeId,
				Labels = ["User"],
				Properties = []
			};
			AnalyticalPatternNode taskNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Task"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Disambiguate the provided natural-language query." },
					{ "name", "Query Disambiguation Task" },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode apNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Analytical_Pattern"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Analytical Pattern for natural-language query disambiguation." },
					{ "name", "Query Disambiguation AP" },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode opNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Query_Disambiguation_Operator", "Operator"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Disambiguation of the natural-language query." },
					{ "name", "Query-Disambiguation" },
					{ "process", "Query Disambiguation" },
					{"query", query },
					{ "startTime", now.ToString("O") }
				}
			};
			List<AnalyticalPatternNode> seedNodes = datasetIds.Select(x => new AnalyticalPatternNode
			{
				Id = x,
				Labels = ["sc:Dataset"],
				Properties = []
			}).ToList();
			AnalyticalPatternNode outputNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["ResultType"],
				Properties = [],
			};

			AnalyticalPattern analyticalPattern = new AnalyticalPattern
			{
				Nodes = new List<AnalyticalPatternNode> { userNode, taskNode, apNode, opNode, outputNode }.Concat(seedNodes).ToList(),
				Edges =
				[
					new AnalyticalPatternEdge
					{
						From = userNode.Id,
						To = taskNode.Id,
						Labels = ["request"]
					},
					new AnalyticalPatternEdge
					{
						From = taskNode.Id,
						To = apNode.Id,
						Labels = ["is_accomplished_by"]
					},
					new AnalyticalPatternEdge
					{
						From = apNode.Id,
						To = opNode.Id,
						Labels = ["consist_of"]
					},
					new AnalyticalPatternEdge
					{
						From = opNode.Id,
						To = outputNode.Id,
						Labels = ["output"]
					}
				]
			};
			analyticalPattern.Edges.AddRange(seedNodes.Select(seedNode => new AnalyticalPatternEdge
			{
				From = seedNode.Id,
				To = opNode.Id,
				Labels = ["input"]
			}));
			return analyticalPattern;
		}

		private static AnalyticalPattern BuildDatasetRecommendationAnalyticalPattern(Guid seedDatasetId, int n, Guid userNodeId)
		{
			DateTime now = DateTime.UtcNow;
			AnalyticalPatternNode userNode = new AnalyticalPatternNode
			{
				Id = userNodeId,
				Labels = ["User"],
				Properties = []
			};
			AnalyticalPatternNode taskNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Task"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Retrieve the top-N recommendations for a given dataset." },
					{ "name", "Get recommendations" },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode apNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Analytical_Pattern"],
				Properties = new Dictionary<string, object>
				{
					{ "description", $"Retrieve top-N recommendations for a given dataset." },
					{ "name", "Dataset-to-Dataset Recommendations AP" },
					{ "process", "recommend" },
					{ "publishedDate", now.ToString("yyyy-MM-dd") },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode opNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["DatasetRecommender_Operator", "Operator"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Dataset-to-Dataset recommender operator." },
					{ "name", "GetRecommendations Operator" },
					{"command", "get_recommendations" },
					{ "n", n },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode seedNode = new AnalyticalPatternNode
			{
				Id = seedDatasetId,
				Labels = ["sc:Dataset"],
				Properties = []
			};
			IEnumerable<AnalyticalPatternNode> outputNodes = Enumerable.Range(0, n).Select(_ => new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["sc:Dataset"],
				Properties = [],
			});

			AnalyticalPattern analyticalPattern = new AnalyticalPattern
			{
				Nodes = new List<AnalyticalPatternNode> { userNode, taskNode, apNode, opNode, seedNode }.Concat(outputNodes).ToList(),
				Edges =
				[
					new AnalyticalPatternEdge
					{
						From = userNode.Id,
						To = taskNode.Id,
						Labels = ["request"]
					},
					new AnalyticalPatternEdge
					{
						From = taskNode.Id,
						To = apNode.Id,
						Labels = ["is_accomplished_by"]
					},
					new AnalyticalPatternEdge
					{
						From = apNode.Id,
						To = opNode.Id,
						Labels = ["consist_of"]
					},
					new AnalyticalPatternEdge
					{
						From = seedNode.Id,
						To = opNode.Id,
						Labels = ["input"]
					}
				]
			};
			analyticalPattern.Edges.AddRange(outputNodes.Select(outputNode => new AnalyticalPatternEdge
			{
				From = opNode.Id,
				To = outputNode.Id,
				Labels = ["output"]
			}));
			return analyticalPattern;
		}

		/// <summary>
		/// Builds an AnalyticalPattern representing an ad-hoc query evaluation with operator, task, user, data, and related
		/// file/dataset/database connection nodes.	
		/// </summary>
		/// <remarks>
		/// The algorith is the following:
		/// <code>
		/// make (user node)-[request]->(task node)-[is_accomplished]->(analytical pattern node)-[consist_of]->(SQL operator node)-[output]->(output node)
		/// for each argument:
		///     if there is already FileObjectNode, continue
		///     make a FileObjectNode for the argument and add to nodes
		///     make an input edge from FileObjectNode to SQLOperatorNode, add to edges
		///     if DatasetNode is not already added, add DatasetNode
		///     make a distribution edge from DatasetNode to FileObjectNode, add to edges
		///     if argument has DatabaseConnectionId:
		///			make a DatabaseConnectionNode if not already made, add to nodes
		///			make a contained_in edge from FileObjectNode to DatabaseConnectionNode, add to edges
		///	return the generated analytical pattern with nodes and edges
		/// </code>
		/// </remarks>
		/// <param name="persist">AdHocQueryEvaluate that provides the SQL query and argument list used to populate operator properties and related
		/// nodes and edges.</param>
		/// <param name="userNodeId">Id of the user node: the subject id of the current user.</param>
		/// <returns>An AnalyticalPattern containing nodes and edges that model the query execution graph, including the analytical
		/// pattern, SQL operator, output, task, user, file objects, datasets, and database connections.</returns>
		private static AnalyticalPattern BuildAdHocAnalyticalPattern(AdHocQueryEvaluate persist, Guid userNodeId)
		{
			DateTime now = DateTime.UtcNow;
			AnalyticalPatternNode analyticalPatternNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Analytical_Pattern"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Ad-Hoc query Analytical Pattern" },
					{ "name", "Query Dataset AP" },
					{ "process", "query" },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode sqlOperatorNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["SQL_Operator", "Query_Operator"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Query execution Operator" },
					{ "name", "DuckDB Query Operator" },
					{ "query", persist.Query },
					{ "queryType", "SELECT" },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternNode outputNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["cr:FileObject", "Data"]
			};
			AnalyticalPatternNode userNode = new AnalyticalPatternNode
			{
				Id = userNodeId,
				Labels = ["User"]
			};
			AnalyticalPatternNode taskNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Task"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Task to query a dataset" },
					{ "name", "Dataset Querying Task" },
					{ "startTime", now.ToString("O") }
				}
			};
			AnalyticalPatternEdge consistEdge = new AnalyticalPatternEdge
			{
				From = analyticalPatternNode.Id,
				To = sqlOperatorNode.Id,
				Labels = ["consist_of"]
			};
			AnalyticalPatternEdge outputEdge = new AnalyticalPatternEdge
			{
				From = sqlOperatorNode.Id,
				To = outputNode.Id,
				Labels = ["output"]
			};
			AnalyticalPatternEdge accomplishedEdge = new AnalyticalPatternEdge
			{
				From = taskNode.Id,
				To = analyticalPatternNode.Id,
				Labels = ["is_accomplished_by"]
			};
			AnalyticalPatternEdge requestEdge = new AnalyticalPatternEdge
			{
				From = userNode.Id,
				To = taskNode.Id,
				Labels = ["request"]
			};
			AnalyticalPattern ap = new AnalyticalPattern
			{
				Nodes = [analyticalPatternNode, sqlOperatorNode, outputNode, userNode, taskNode],
				Edges = [consistEdge, outputEdge, accomplishedEdge, requestEdge]
			};

			HashSet<Guid> fileObjectNodes = [];
			HashSet<Guid> datasetNodes = [];
			HashSet<Guid> dbConnNodes = [];

			foreach (AdHocQueryEvaluateArgument argument in persist.Arguments ?? [])
			{
				if (fileObjectNodes.Contains(argument.FileObjectId.Value)) continue;
				ap.Nodes.Add(new AnalyticalPatternNode
				{
					Id = argument.FileObjectId.Value,
					Labels = ["cr:FileObject"],
				});
				fileObjectNodes.Add(argument.FileObjectId.Value);
				ap.Edges.Add(new AnalyticalPatternEdge
				{
					From = argument.FileObjectId.Value,
					To = sqlOperatorNode.Id,
					Labels = ["input"],
					Properties = new Dictionary<string, object>
					{
						{ "argname", argument.ArgName },
					},
				});
				if (!datasetNodes.Contains(argument.DatasetId.Value))
				{
					ap.Nodes.Add(new AnalyticalPatternNode
					{
						Id = argument.DatasetId.Value,
						Labels = ["sc:Dataset"],
					});
					datasetNodes.Add(argument.DatasetId.Value);
				}
				ap.Edges.Add(new AnalyticalPatternEdge
				{
					From = argument.DatasetId.Value,
					To = argument.FileObjectId.Value,
					Labels = ["distribution"],
				});
				if (argument.DatabaseConnectionId.HasValue)
				{
					if (!dbConnNodes.Contains(argument.DatabaseConnectionId.Value))
					{
						ap.Nodes.Add(new AnalyticalPatternNode
						{
							Id = argument.DatabaseConnectionId.Value,
							Labels = ["dg:DatabaseConnection"],
						});
						dbConnNodes.Add(argument.DatabaseConnectionId.Value);
					}
					ap.Edges.Add(new AnalyticalPatternEdge
					{
						From = argument.FileObjectId.Value,
						To = argument.DatabaseConnectionId.Value,
						Labels = ["contained_in"]
					});
				}
			}

			return ap;
		}

		private static AnalyticalPattern BuildDatasetUpdateAnalyticalPattern(DatasetPersist model, Guid userNodeId)
		{
			DateTime now = DateTime.UtcNow;
			AnalyticalPatternNode analyticalPatternNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Analytical_Pattern"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Analytical Pattern to update a dataset" },
					{ "name", "Update Dataset AP" },
					{ "process", "update" },
					{ "publishedDate", now.ToString("yyyy-MM-dd") },
					{ "startTime", now.ToString("HH:mm:ss") }
				}
			};
			AnalyticalPatternNode operatorNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["DataModelManagement_Operator", "Operator"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "An operator to update a dataset into DataGEMS" },
					{ "name", "Update Operator" },
					{ "command", "update" },
					{ "publishedDate", now.ToString("yyyy-MM-dd") },
					{ "startTime", now.ToString("HH:mm:ss") },
					{ "step", 1 }
				}
			};

			AnalyticalPatternNode datasetNode = new AnalyticalPatternNode
			{
				Id = model.Id.Value,
				Labels = ["sc:Dataset"],
				Properties = []
			};
			if (model.Headline != null) datasetNode.Properties["headline"] = model.Headline;
			if (model.DatePublished != null) datasetNode.Properties["datePublished"] = model.DatePublished;
			if (model.License != null) datasetNode.Properties["license"] = model.License;
			if (model.Language != null) datasetNode.Properties["inLanguage"] = model.Language;
			if (model.CiteAs != null) datasetNode.Properties["citeAs"] = model.CiteAs;
			if (model.Country != null) datasetNode.Properties["country"] = model.Country.FirstOrDefault();
			if (model.Description != null) datasetNode.Properties["description"] = model.Description;
			if (model.Doi != null) datasetNode.Properties["doi"] = model.Doi;
			if (model.FieldOfScience != null) datasetNode.Properties["fieldOfScience"] = model.FieldOfScience;
			if (model.Keywords != null) datasetNode.Properties["keywords"] = model.Keywords;
			if (model.Name != null) datasetNode.Properties["name"] = model.Name;
			if (model.Url != null) datasetNode.Properties["url"] = model.Url;

			AnalyticalPatternNode userNode = new AnalyticalPatternNode
			{
				Id = userNodeId,
				Labels = ["User"]
			};
			AnalyticalPatternNode taskNode = new AnalyticalPatternNode
			{
				Id = Guid.NewGuid(),
				Labels = ["Task"],
				Properties = new Dictionary<string, object>
				{
					{ "description", "Task to update a dataset" },
					{ "name", "Dataset Updating Task" },
				}
			};

			AnalyticalPatternEdge consistEdge = new AnalyticalPatternEdge
			{
				From = analyticalPatternNode.Id,
				To = operatorNode.Id,
				Labels = ["consist_of"]
			};

			AnalyticalPatternEdge inputEdge = new AnalyticalPatternEdge
			{
				From = datasetNode.Id,
				To = operatorNode.Id,
				Labels = ["input"]
			};
			AnalyticalPatternEdge accomplishedEdge = new AnalyticalPatternEdge
			{
				From = taskNode.Id,
				To = analyticalPatternNode.Id,
				Labels = ["is_accomplished"]
			};
			AnalyticalPatternEdge requestEdge = new AnalyticalPatternEdge
			{
				From = userNode.Id,
				To = taskNode.Id,
				Labels = ["request"]
			};

			return new AnalyticalPattern
			{
				Nodes = [analyticalPatternNode, operatorNode, datasetNode, userNode, taskNode],
				Edges = [consistEdge, inputEdge, accomplishedEdge, requestEdge]
			};
		}
	}

}
