using Cite.Tools.Json;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.AccessToken;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.LogTracking;
using DataGEMS.Gateway.App.Service.CrossDatasetDiscovery.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using System.Net.Http.Headers;
using System.Text;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery
{
	public class CrossDatasetDiscoveryHttpService : ICrossDatasetDiscoveryService
	{
		private readonly IAccessTokenService _accessTokenService;
		private readonly IHttpClientFactory _httpClientFactory;
		private readonly CrossDatasetDiscoveryHttpConfig _config;
		private readonly LogTrackingCorrelationConfig _logTrackingCorrelationConfig;
		private readonly LogCorrelationScope _logCorrelationScope;
		private readonly ILogger<CrossDatasetDiscoveryHttpService> _logger;
		private readonly RequestTokenIntercepted _requestAccessToken;
		private readonly ErrorThesaurus _errors;
		private readonly JsonHandlingService _jsonHandlingService;

		public CrossDatasetDiscoveryHttpService(
			IHttpClientFactory httpClientFactory,
			IAccessTokenService accessTokenService,
			CrossDatasetDiscoveryHttpConfig config,
			LogTrackingCorrelationConfig logTrackingCorrelationConfig,
			LogCorrelationScope logCorrelationScope,
			RequestTokenIntercepted requestAccessToken,
			ILogger<CrossDatasetDiscoveryHttpService> logger,
			JsonHandlingService jsonHandlingService,
			ErrorThesaurus errors)
		{
			this._httpClientFactory = httpClientFactory;
			this._accessTokenService = accessTokenService;
			this._config = config;
			this._logTrackingCorrelationConfig = logTrackingCorrelationConfig;
			this._logCorrelationScope = logCorrelationScope;
			this._requestAccessToken = requestAccessToken;
			this._logger = logger;
			this._jsonHandlingService = jsonHandlingService;
			this._errors = errors;
		}

		public async Task<List<DatasetStatus>> IsInCrossDatasetDiscovery(List<Guid> datasetIds)
		{
			List<Guid> distinctIds = datasetIds?.Where(x => x != Guid.Empty).Distinct().ToList() ?? [];
			if (distinctIds.Count == 0) return [];

			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			//The service accepts a bounded number of dataset ids per request
			int batchSize = this._config.DatasetStatusMaxBatchSize > 0 ? this._config.DatasetStatusMaxBatchSize : 100;

			//Task.WhenAll keeps the batch order, so the result keeps the order of the requested ids
			DatasetStatusResponse[] responses = await Task.WhenAll(distinctIds
				.Chunk(batchSize)
				.Select(batch => this.RequestDatasetStatus(batch.ToList(), token)));

			return responses
				.Where(x => x?.Datasets != null)
				.SelectMany(x => x.Datasets)
				.ToList();
		}

		private async Task<DatasetStatusResponse> RequestDatasetStatus(List<Guid> datasetIds, String token)
		{
			string requestUrl = $"{this._config.BaseUrl}{this._config.DatasetStatusEndpoint}";
			string requestBody = this._jsonHandlingService.ToJson(new DatasetStatusRequest { DatasetIds = datasetIds });
			this._logger.Debug("Sending request to {requestUrl} with body {requestBody}", requestUrl, requestBody);

			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl)
			{
				Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			try { return this._jsonHandlingService.FromJson<DatasetStatusResponse>(content); }
			catch (System.Exception ex)
			{
				this._logger.LogError(ex, "Failed to parse response: {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.CrossDatasetDiscovery, this._logCorrelationScope.CorrelationId, ex);
			}
		}

		private async Task<string> SendRequest(HttpRequestMessage request)
		{
			HttpResponseMessage response = null;
			try
			{
				response = await this._httpClientFactory.CreateClient().SendAsync(request);
				this._logger.Debug("Received response with status code {statusCode}", response?.StatusCode);
			}
			catch (System.Exception ex)
			{
				this._logger.Error(ex, $"could not complete the request. response was {response?.StatusCode}");
				throw new DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.CrossDatasetDiscovery, this._logCorrelationScope.CorrelationId);
			}

			try { response.EnsureSuccessStatusCode(); }
			catch (System.Exception ex)
			{
				String errorPayload = null;
				try { errorPayload = await response.Content.ReadAsStringAsync(); } catch (System.Exception) { }
				this._logger.Error(ex, "non successful response. StatusCode was {statusCode} and Payload {errorPayload}", response?.StatusCode, errorPayload);
				throw new DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.CrossDatasetDiscovery, this._logCorrelationScope.CorrelationId, errorPayload);
			}
			String content = await response.Content.ReadAsStringAsync();
			this._logger.Debug("Response content: {content}", content);
			return content;
		}
	}
}
