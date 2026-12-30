using Cite.Tools.Common.Extensions;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Json;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.AccessToken;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Exception;
using DataGEMS.Gateway.App.LogTracking;
using DataGEMS.Gateway.App.Service.DataManagement;
using DataGEMS.Gateway.App.Service.DataManagement.Model;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Newtonsoft.Json.Linq;

namespace DataGEMS.Gateway.App.Query
{
	public class DatasetHttpQuery : Cite.Tools.Data.Query.IQuery
	{
		private List<Guid> _ids { get; set; }
		//TODO: Apply exclude filter
		private List<Guid> _excludedIds { get; set; }
		private List<Guid> _collectionIds { get; set; }
		private List<String> _mimeTypes { get; set; }
		private List<string> _types { get; set; }
		private Common.Enum.DatasetState? _datasetStatus { get; set; }
		private DateTime? _publishedFrom { get; set; }
		private DateTime? _publishedTo { get; set; }
		private String _like { get; set; }
		private List<string> _fieldsOfScience { get; set; }
		private string _license { get; set; }
		private string _uploadedBy { get; set; }
		private long? _minSizeBytes { get; set; }
		private long? _maxSizeBytes { get; set; }
		public Paging Page { get; set; }
		public Ordering Order { get; set; }

		private readonly IAccessTokenService _accessTokenService;
		private readonly IHttpClientFactory _httpClientFactory;
		private readonly DataManagementHttpConfig _config;
		private readonly LogTrackingCorrelationConfig _logTrackingCorrelationConfig;
		private readonly LogCorrelationScope _logCorrelationScope;
		private readonly ILogger<DatasetHttpQuery> _logger;
		private readonly RequestTokenIntercepted _requestAccessToken;
		private readonly ErrorThesaurus _errors;
		private readonly JsonHandlingService _jsonHandlingService;
		private readonly QueryFactory _queryFactory;

		public DatasetHttpQuery(
			IHttpClientFactory httpClientFactory,
			IAccessTokenService accessTokenService,
			DataManagementHttpConfig config,
			LogTrackingCorrelationConfig logTrackingCorrelationConfig,
			LogCorrelationScope logCorrelationScope,
			RequestTokenIntercepted requestAccessToken,
			ILogger<DatasetHttpQuery> logger,
			JsonHandlingService jsonHandlingService,
			ErrorThesaurus errors,
			QueryFactory queryFactory)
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
			this._queryFactory = queryFactory;
		}

		public DatasetHttpQuery Ids(IEnumerable<Guid> ids) { this._ids = ids?.ToList(); return this; }
		public DatasetHttpQuery Ids(Guid id) { this._ids = id.AsList(); return this; }
		public DatasetHttpQuery ExcludedIds(IEnumerable<Guid> excludedIds) { this._excludedIds = excludedIds?.ToList(); return this; }
		public DatasetHttpQuery ExcludedIds(Guid excludedId) { this._excludedIds = excludedId.AsList(); return this; }
		public DatasetHttpQuery CollectionIds(IEnumerable<Guid> collectionIds) { this._collectionIds = collectionIds?.ToList(); return this; }
		public DatasetHttpQuery CollectionIds(Guid collectionId) { this._collectionIds = collectionId.AsList(); return this; }
		public DatasetHttpQuery Like(String like) { this._like = like; return this; }
		public DatasetHttpQuery License(string license) { this._license = license; return this; }
		public DatasetHttpQuery Types(IEnumerable<string> types) { this._types = types?.ToList(); return this; }
		public DatasetHttpQuery Types(string type) { this._types = type.AsList(); return this; }
		public DatasetHttpQuery MimeTypes(IEnumerable<string> mimeTypes) { this._mimeTypes = mimeTypes?.ToList(); return this; }
		public DatasetHttpQuery MimeTypes(string mimeType) { this._mimeTypes = mimeType.AsList(); return this; }
		public DatasetHttpQuery FieldsOfScience(IEnumerable<string> fieldsOfScience) { this._fieldsOfScience = fieldsOfScience?.ToList(); return this; }
		public DatasetHttpQuery FieldsOfScience(string fieldOfScience) { this._fieldsOfScience = fieldOfScience.AsList(); return this; }
		public DatasetHttpQuery State(Common.Enum.DatasetState state) { this._datasetStatus = state; return this; }
		public DatasetHttpQuery PublishedFrom(DateTime date) { this._publishedFrom = date; return this; }
		public DatasetHttpQuery PublishedTo(DateTime date) { this._publishedTo = date; return this; }
		public DatasetHttpQuery UploadedBy(string subjectId) { this._uploadedBy = subjectId; return this; }
		public DatasetHttpQuery MinSizeBytes(long minSizeBytes) { this._minSizeBytes = minSizeBytes; return this; }
		public DatasetHttpQuery MaxSizeBytes(long maxSizeBytes) { this._maxSizeBytes = maxSizeBytes; return this; }


		protected bool IsFalseQuery()
		{
			return this._ids.IsNotNullButEmpty() || this._excludedIds.IsNotNullButEmpty() || this._collectionIds.IsNotNullButEmpty() ||
				this._types.IsNotNullButEmpty() || this._mimeTypes.IsNotNullButEmpty() || this._fieldsOfScience.IsNotNullButEmpty();
		}

		public async Task<QueryResult> CollectAsync()
		{
			return await this.CollectAsync(null);
		}

		public async Task<QueryResult> CollectAsync(IFieldSet projection)
		{
			if (this.IsFalseQuery()) return new QueryResult() { Items = new List<Dataset>() };

			string token = await this._accessTokenService.GetExchangeAccessTokenAsync(this._requestAccessToken.AccessToken, this._config.Scope);
			if (token == null) throw new DGApplicationException(this._errors.TokenExchange.Code, this._errors.TokenExchange.Message);

			QueryString? filter = await this.CreateFilterQueryAsync();
			if (!filter.HasValue) return new QueryResult() { Items = new List<Dataset>() };
			QueryString qs = this.BuildProjection(filter.Value, projection);
			qs = this.BuildOrdering(qs, this.Order);

			Boolean hasPage = this.Page != null && !this.Page.IsEmpty;
			long from = hasPage ? this.Page.Offset : 0;
			long to = hasPage ? from + this.Page.Size : long.MaxValue;

			//GOTCHA: DMM limits the count and needs an offset that is a multiple of it, so any other range is cut out of whole batches
			int count = this._config.DatasetQueryBatchSize;
			if (hasPage && this.Page.Size > 0 && this.Page.Size <= count && from % this.Page.Size == 0) count = this.Page.Size;

			List<DatasetQueryList.Dataset> datasets = new List<DatasetQueryList.Dataset>();
			long offset = from - from % count;
			int? total;
			Boolean hasMore;
			do
			{
				DatasetQueryList batch = await this.CollectBatchAsync(qs, offset, count, token);
				List<DatasetQueryList.Dataset> found = batch.Datasets ?? new List<DatasetQueryList.Dataset>();
				datasets.AddRange(found.Where((x, index) => offset + index >= from && offset + index < to));

				total = batch.Total;
				offset += count;
				hasMore = total.HasValue ? offset < total.Value : found.Count == count;
			} while (hasMore && offset < to);

			return new QueryResult() { Items = this.ConvertDataset(datasets), Offset = (int)from, Count = datasets.Count, Total = total ?? 0 };
		}

		private async Task<DatasetQueryList> CollectBatchAsync(QueryString qs, long offset, int count, string token)
		{
			qs = qs.Add("offset", offset.ToString()).Add("count", count.ToString());
			this._logger.Debug("Sending request to {url}", $"{this._config.BaseUrl}{this._config.DatasetQueryEndpoint}{qs.ToString()}");
			HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, $"{this._config.BaseUrl}{this._config.DatasetQueryEndpoint}{qs.ToString()}");
			request.Headers.Add(HeaderNames.Accept, "application/json");
			request.Headers.Add(HeaderNames.Authorization, $"Bearer {token}");
			request.Headers.Add(this._logTrackingCorrelationConfig.HeaderName, this._logCorrelationScope.CorrelationId);

			String content = await this.SendRequest(request);
			DatasetQueryList model = null;
			try { model = this._jsonHandlingService.FromJson<DatasetQueryList>(content); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, "problem converting response {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.DataManagement, this._logCorrelationScope.CorrelationId, ex);
			}
			if (model == null)
			{
				this._logger.LogError("empty response could not be converted {content}", content);
				throw new DGIncompatibleResponseException(this._errors.IncompatibleResponse.Code, this._errors.IncompatibleResponse.Message, UnderpinningServiceType.DataManagement, this._logCorrelationScope.CorrelationId);
			}
			if (model.Code != 200) throw new DGUnderpinningException(this._errors.UnderpinningService.Code, model.Message, model.Code, UnderpinningServiceType.DataManagement, this._logCorrelationScope.CorrelationId);
			return model;
		}

		private async Task<QueryString?> CreateFilterQueryAsync()
		{
			QueryString qs = new QueryString();

			List<Guid> datasetIdsToUse = null;
			if (this._collectionIds != null && this._collectionIds.Count > 0)
			{
				List<Guid> collectionDatasetIds = await this._queryFactory.Query<DatasetCollectionQuery>()
					.Authorize(Authorization.AuthorizationFlags.Any)
					.DisableTracking()
					.CollectionIds(this._collectionIds)
					.AsDistinct()
					.CollectAsync(x => x.DatasetId);
				if (collectionDatasetIds.Count == 0) return null;
				if (this._ids == null || this._ids.Count == 0) datasetIdsToUse = collectionDatasetIds;
				else
				{
					datasetIdsToUse = this._ids.Intersect(collectionDatasetIds).ToList();
					if (datasetIdsToUse.Count == 0) return null;
				}
			}
			else if (this._ids != null && this._ids.Count > 0) datasetIdsToUse = this._ids;

			if (datasetIdsToUse != null && datasetIdsToUse.Count > 0) datasetIdsToUse.ForEach(x => qs = qs.Add("nodeIds", x.ToString()));
			if (this._like != null) qs = qs.Add("like", $"*{this._like}*");
			if (this._license != null) qs = qs.Add("license", this._license);
			if (this._types != null) this._types.ForEach(x => qs = qs.Add("types", x));
			if (this._publishedFrom != null) qs = qs.Add("publishedFrom", this._publishedFrom.Value.ToString("yyyy-MM-dd"));
			if (this._publishedTo != null) qs = qs.Add("publishedTo", this._publishedTo.Value.ToString("yyyy-MM-dd"));
			if (this._datasetStatus != null) qs = qs.Add("status", this._datasetStatus.Value.ToString().ToLower());
			if (this._mimeTypes != null) this._mimeTypes.ForEach(x => qs = qs.Add("mimeTypes", x));
			if (this._fieldsOfScience != null) this._fieldsOfScience.ForEach(x => qs = qs.Add("fieldsOfScience", x));
			if (!String.IsNullOrEmpty(this._uploadedBy)) qs = qs.Add("uploadedBy", this._uploadedBy);
			if (this._minSizeBytes != null) qs = qs.Add("minSizeBytes", this._minSizeBytes.Value.ToString());
			if (this._maxSizeBytes != null) qs = qs.Add("maxSizeBytes", this._maxSizeBytes.Value.ToString());

			return qs;
		}

		private QueryString BuildOrdering(QueryString qs, Ordering ordering)
		{
			if (ordering == null || ordering.IsEmpty) return qs;

			Boolean matched = true;
			foreach (OrderingFieldResolver orderBy in ordering.Items.Select(x => new OrderingFieldResolver(x)).ToList())
			{
				if (orderBy.Match(nameof(Model.Dataset.Id))) qs = qs.Add("orderBy", "id");
				else if (orderBy.Match(nameof(Model.Dataset.Name))) qs = qs.Add("orderBy", "name");
				else if (orderBy.Match(nameof(Model.Dataset.DatePublished))) qs = qs.Add("orderBy", "datePublished");
				else if (orderBy.Match(nameof(Model.Dataset.Size))) qs = qs.Add("orderBy", "size");
				else matched = false;
			}
			if (matched) qs = qs.Add("direction", new OrderingFieldResolver(ordering.Items.FirstOrDefault()).IsAscending ? "1" : "-1");

			return qs;
		}

		private QueryString BuildProjection(QueryString qs, IFieldSet projection)
		{
			projection = projection ?? new FieldSet();
			if (projection.HasField(nameof(Model.Dataset.ProfileRaw))) return qs;

			List<String> fields = new List<string>();
			if (projection.HasField(nameof(Model.Dataset.Headline))) fields.Add("headline");
			if (projection.HasField(nameof(Model.Dataset.FieldOfScience))) fields.Add("fieldOfScience");
			if (projection.HasField(nameof(Model.Dataset.Name))) fields.Add("name");
			if (projection.HasField(nameof(Model.Dataset.Url))) fields.Add("url");
			if (projection.HasField(nameof(Model.Dataset.DatePublished))) fields.Add("datePublished");
			if (projection.HasField(nameof(Model.Dataset.License))) fields.Add("license");
			if (projection.HasField(nameof(Model.Dataset.Keywords))) fields.Add("keywords");
			if (projection.HasField(nameof(Model.Dataset.Description))) fields.Add("description");
			if (projection.HasField(nameof(Model.Dataset.Language))) fields.Add("inLanguage");
			if (projection.HasField(nameof(Model.Dataset.ArchivedAt))) fields.Add("archivedAt");
			if (projection.HasField(nameof(Model.Dataset.CiteAs))) fields.Add("citeAs");
			if (projection.HasField(nameof(Model.Dataset.Country))) fields.Add("country");
			if (projection.HasField(nameof(Model.Dataset.Doi))) fields.Add("doi");
			//GOTCHA: the profiled flag of the features is read from the status, so we need it in the projection to avoid an additional query to the DMM
			if (projection.HasField(nameof(Model.Dataset.Status)) || projection.HasField(nameof(Model.Dataset.Features))) fields.Add("status");
			if (projection.HasField(nameof(Model.Dataset.UploadedBy))) fields.Add("uploadedBy");
			if (projection.HasField(nameof(Model.Dataset.Size))) fields.Add("size");
			if (projection.HasField(nameof(Model.Dataset.EncodingFormat))) fields.Add("encodingFormat");

			//GOTCHA: DMM returns every property when none is requested, so ask for the smallest one; the builder only keeps the fields in f=
			if (fields.Count == 0) fields.Add("name");

			fields.ForEach(x => qs = qs.Add("properties", x));

			return qs;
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
				throw new DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.DataManagement, this._logCorrelationScope.CorrelationId);
			}

			try { response.EnsureSuccessStatusCode(); }
			catch (System.Exception ex)
			{
				String errorPayload = null;
				try { errorPayload = await response.Content.ReadAsStringAsync(); } catch (System.Exception) { }
				this._logger.Error(ex, "non successful response. StatusCode was {statusCode} and Payload {errorPayload}", response?.StatusCode, errorPayload);
				throw new Exception.DGUnderpinningException(this._errors.UnderpinningService.Code, this._errors.UnderpinningService.Message, (int?)response?.StatusCode, UnderpinningServiceType.DataManagement, this._logCorrelationScope.CorrelationId, errorPayload);
			}
			String content = await response.Content.ReadAsStringAsync();
			this._logger.Debug("Response content: {content}", content);
			return content;
		}

		private List<Dataset> ConvertDataset(List<DatasetQueryList.Dataset> responseDatasets)
		{
			List<Dataset> items = new List<Dataset>();
			foreach (DatasetQueryList.Dataset ds in responseDatasets)
			{
				foreach (Dictionary<String, Object> node in ds.Nodes.Where(x => x.ContainsKey("labels") && Common.Extensions.JArrayToList(x["labels"]) != null && Common.Extensions.JArrayToList(x["labels"]).Contains("sc:Dataset")))
				{
					try
					{
						JObject properties = node.ContainsKey("properties") && node["properties"] != null && node["properties"] is JObject ? (JObject)node["properties"] : null;
						var extractedId = node.ContainsKey("id") && node["id"] != null ? node["id"] : null;
						if (properties == null)
						{
							continue;
						}
						items.Add(new Dataset
						{
							Id = new Guid((string)extractedId),
							Name = Common.Extensions.TransformJTokenToString(properties, "name"),
							ArchivedAt = Common.Extensions.TransformJTokenToString(properties, "archivedAt"),
							Description = Common.Extensions.TransformJTokenToString(properties, "description"),
							CiteAs = Common.Extensions.TransformJTokenToString(properties, "citeAs"),
							License = Common.Extensions.TransformJTokenToString(properties, "license"),
							Url = Common.Extensions.TransformJTokenToString(properties, "url"),
							Headline = Common.Extensions.TransformJTokenToString(properties, "headline"),
							Keywords = Common.Extensions.TransformJTokenToStringList(properties, "keywords"),
							FieldOfScience = Common.Extensions.TransformJTokenToStringList(properties, "fieldOfScience"),
							Language = Common.Extensions.TransformJTokenToStringList(properties, "inLanguage"),
							Country = [Common.Extensions.TransformJTokenToString(properties, "country")],
							DatePublished = Common.Extensions.TransformJTokenToDateOnly(properties, "datePublished"),
							Status = Common.Extensions.TransformJTokenToString(properties, "status"),
							Doi = Common.Extensions.TransformJTokenToString(properties, "doi"),
							UploadedBy = Common.Extensions.TransformJTokenToString(properties, "uploadedBy"),
							Size = Common.Extensions.TransformJTokenToLong(properties, "size"),
							EncodingFormat = Common.Extensions.TransformJTokenToStringList(properties, "encodingFormat"),
							//TODO: Must hide sensite information
							ProfileRaw = ds,
							//TODO: Access
							//TODO: Distribution
							//TODO: RecordSet
							//TODO: Type

						});
					}
					catch (System.Exception ex)
					{
						this._logger.Error(ex, "problem converting dataset properties. Skipping item {item}", node);
						continue;
					}

				}
			}
			return items;
		}

		public class QueryResult
		{
			public List<Dataset> Items { get; set; }
			public int Offset { get; set; }
			public int Count { get; set; }
			public int Total { get; set; }
		}
	}
}
