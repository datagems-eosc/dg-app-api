using Cite.Tools.Data.Builder;
using Cite.Tools.FieldSet;
using Cite.Tools.Json;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.AccessToken;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.LogTracking;
using DataGEMS.Gateway.App.Service.UserProfiler.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using System.Net.Http.Headers;
using System.Text;

namespace DataGEMS.Gateway.App.Service.UserProfiler
{
	public class UserProfilerHttpService : IUserProfilerService
	{
		private readonly IAccessTokenService _accessTokenService;
		private readonly IHttpClientFactory _httpClientFactory;
		private readonly UserProfilerHttpConfig _config;
		private readonly LogTrackingCorrelationConfig _logTrackingCorrelationConfig;
		private readonly LogCorrelationScope _logCorrelationScope;
		private readonly ILogger<UserProfilerHttpService> _logger;
		private readonly RequestTokenIntercepted _requestAccessToken;
		private readonly ErrorThesaurus _errors;
		private readonly JsonHandlingService _jsonHandlingService;
		private readonly BuilderFactory _builderFactory;

		public UserProfilerHttpService(
			IAccessTokenService accessTokenService,
			IHttpClientFactory httpClientFactory,
			UserProfilerHttpConfig config,
			LogTrackingCorrelationConfig logTrackingCorrelationConfig,
			LogCorrelationScope logCorrelationScope,
			ILogger<UserProfilerHttpService> logger,
			RequestTokenIntercepted requestAccessToken,
			ErrorThesaurus errors,
			JsonHandlingService jsonHandlingService,
			BuilderFactory builderFactory)
		{
			this._accessTokenService = accessTokenService;
			this._httpClientFactory = httpClientFactory;
			this._config = config;
			this._logTrackingCorrelationConfig = logTrackingCorrelationConfig;
			this._logCorrelationScope = logCorrelationScope;
			this._logger = logger;
			this._requestAccessToken = requestAccessToken;
			this._errors = errors;
			this._jsonHandlingService = jsonHandlingService;
			this._builderFactory = builderFactory;
		}

		public async Task BootstrapAsync()
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			String requestUrl = $"{this._config.BaseUrl}{this._config.BootstrapEndpoint}";
			this._logger.Debug("Sending request to {requestUrl}", requestUrl);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUrl);
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			await this.SendRequest(httpRequest);
		}

		public async Task<App.Model.UserProfile> GetMeAsync(IFieldSet fieldSet)
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			String requestUrl = $"{this._config.BaseUrl}{this._config.MeEndpoint}";
			this._logger.Debug("Sending request to {requestUrl}", requestUrl);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			UserProfileResponse rawResponse = null;
			try { rawResponse = this._jsonHandlingService.FromJson<UserProfileResponse>(content); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, "Failed to parse response: {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId, ex);
			}
			return await this._builderFactory.Builder<App.Model.Builder.UserProfileBuilder>().Authorize(AuthorizationFlags.Any).Build(fieldSet, rawResponse);
		}

		public async Task<App.Model.UserProfile> UpdateMeAsync(App.Model.UserProfilePersist model, IFieldSet fieldSet)
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			UserProfileRequest updateRequest = new UserProfileRequest
			{
				DateOfBirth = model.DateOfBirth,
				Affiliation = model.Affiliation,
				Location = model.Location == null ? null : new UserProfileRequest.LocationInfo
				{
					City = model.Location.City,
					Country = model.Location.Country
				}
			};

			String requestUrl = $"{this._config.BaseUrl}{this._config.UpdateMeEndpoint}";
			String requestBody = this._jsonHandlingService.ToJson(updateRequest);
			this._logger.Debug("Sending request to {requestUrl} with body {requestBody}", requestUrl, requestBody);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Patch, requestUrl)
			{
				Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			UserProfileResponse rawResponse = null;
			try { rawResponse = this._jsonHandlingService.FromJson<UserProfileResponse>(content); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, "Failed to parse response: {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId, ex);
			}
			return await this._builderFactory.Builder<App.Model.Builder.UserProfileBuilder>().Authorize(AuthorizationFlags.Any).Build(FieldSet.Build(fieldSet, nameof(App.Model.UserProfile.UserId)), rawResponse);
		}

		public async Task<App.Model.Orcid> GetOrcidSummaryAsync(String orcidId, IFieldSet fieldSet)
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			String requestUrl = $"{this._config.BaseUrl}{this._config.OrcidSummaryEndpoint.Replace("{id}", orcidId)}";
			this._logger.Debug("Sending request to {requestUrl}", requestUrl);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			OrcidResponse rawResponse = null;
			try { rawResponse = this._jsonHandlingService.FromJson<OrcidResponse>(content); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, "Failed to parse response: {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId, ex);
			}
			return await this._builderFactory.Builder<App.Model.Builder.OrcidBuilder>().Authorize(AuthorizationFlags.Any).Build(fieldSet, rawResponse);
		}

		public async Task<App.Model.UserProfile> LinkOrcidAsync(App.Model.UserProfileOrcidPersist model, IFieldSet fieldSet)
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			UserProfileOrcidRequest linkRequest = new UserProfileOrcidRequest
			{
				Id = model.Id
			};

			String requestUrl = $"{this._config.BaseUrl}{this._config.LinkOrcidEndpoint}";
			String requestBody = this._jsonHandlingService.ToJson(linkRequest);
			this._logger.Debug("Sending request to {requestUrl} with body {requestBody}", requestUrl, requestBody);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Put, requestUrl)
			{
				Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
			};
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			UserProfileResponse rawResponse = null;
			try { rawResponse = this._jsonHandlingService.FromJson<UserProfileResponse>(content); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, "Failed to parse response: {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId, ex);
			}
			return await this._builderFactory.Builder<App.Model.Builder.UserProfileBuilder>().Authorize(AuthorizationFlags.Any).Build(FieldSet.Build(fieldSet, nameof(App.Model.UserProfile.UserId)), rawResponse);
		}

		public async Task UnlinkOrcidAsync()
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			String requestUrl = $"{this._config.BaseUrl}{this._config.UnlinkOrcidEndpoint}";
			this._logger.Debug("Sending request to {requestUrl}", requestUrl);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Delete, requestUrl);
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			await this.SendRequest(httpRequest);
		}

		public async Task<App.Model.UserProfileKeywords> GetMyKeywordsAsync(IFieldSet fieldSet)
		{
			String token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			String requestUrl = $"{this._config.BaseUrl}{this._config.KeywordsEndpoint}";
			this._logger.Debug("Sending request to {requestUrl}", requestUrl);
			HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
			httpRequest.Headers.Add(HeaderNames.Accept, "application/json");
			httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
			httpRequest.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(httpRequest);
			UserProfileKeywordsResponse rawResponse = null;
			try { rawResponse = this._jsonHandlingService.FromJson<UserProfileKeywordsResponse>(content); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, "Failed to parse response: {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId, ex);
			}
			return await this._builderFactory.Builder<App.Model.Builder.UserProfileKeywordsBuilder>().Authorize(AuthorizationFlags.Any).Build(fieldSet, rawResponse);
		}

		private async Task<String> SendRequest(HttpRequestMessage request)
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
				throw new DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId);
			}

			try { response.EnsureSuccessStatusCode(); }
			catch (System.Exception ex)
			{
				String errorPayload = null;
				try { errorPayload = await response.Content.ReadAsStringAsync(); } catch (System.Exception) { }
				this._logger.Error(ex, "non successful response. StatusCode was {statusCode} and Payload {errorPayload}", response?.StatusCode, errorPayload);
				throw new Exception.DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.UserProfiler, this._logCorrelationScope.CorrelationId, errorPayload);
			}
			String content = await response.Content.ReadAsStringAsync();
			this._logger.Debug("Response content: {content}", content);
			return content;
		}
	}
}
