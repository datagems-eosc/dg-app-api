using Cite.Tools.Common.Extensions;
using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Json;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.Authorization;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.CrossDatasetDiscovery;
using DataGEMS.Gateway.App.Service.DatasetPackaging;
using DataGEMS.Gateway.App.Service.DatasetRecommender;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Model.Builder
{
	public class DatasetBuilder : PrimitiveBuilder<Model.Dataset, Service.DataManagement.Model.Dataset>
	{
		private readonly QueryFactory _queryFactory;
		private readonly BuilderFactory _builderFactory;
		private readonly IAuthorizationContentResolver _authorizationContentResolver;
		private readonly JsonHandlingService _jsonHandlingService;
		private readonly IDatasetRecommenderService _datasetRecommenderService;
		private readonly IDatasetPackagingService _datasetPackagingService;
		private readonly ICrossDatasetDiscoveryService _crossDatasetDiscoveryService;

		private AuthorizationFlags _authorize { get; set; } = AuthorizationFlags.None;

		public DatasetBuilder(
			QueryFactory queryFactory,
			BuilderFactory builderFactory,
			IAuthorizationContentResolver authorizationContentResolver,
			ILogger<DatasetBuilder> logger,
			JsonHandlingService jsonHandlingService,
			IDatasetRecommenderService datasetRecommenderService,
			IDatasetPackagingService datasetPackagingService,
			ICrossDatasetDiscoveryService crossDatasetDiscoveryService) : base(logger)
		{
			this._queryFactory = queryFactory;
			this._builderFactory = builderFactory;
			this._authorizationContentResolver = authorizationContentResolver;
			this._jsonHandlingService = jsonHandlingService;
			this._datasetRecommenderService = datasetRecommenderService;
			this._datasetPackagingService = datasetPackagingService;
			this._crossDatasetDiscoveryService = crossDatasetDiscoveryService;
		}

		public DatasetBuilder Authorize(AuthorizationFlags flags) { this._authorize = flags; return this; }

		public override async Task<List<Model.Dataset>> Build(IFieldSet fields, IEnumerable<Service.DataManagement.Model.Dataset> datas)
		{
			this._logger.Debug(new MapLogEntry("building").And("type", nameof(Model.Dataset)).And("fields", fields).And("dataCount", datas?.Count()));
			if (fields == null || fields.IsEmpty()) return Enumerable.Empty<Model.Dataset>().ToList();

			IFieldSet collectionFields = fields.ExtractPrefixed(this.AsPrefix(nameof(Model.Dataset.Collections)));
			Dictionary<Guid, List<Model.Collection>> collectionMap = await this.CollectCollections(collectionFields, datas);

			IFieldSet permissionFields = fields.ExtractPrefixed(this.AsPrefix(nameof(Model.Dataset.Permissions)));
			Dictionary<Guid, HashSet<String>> datasetAffiliatedRoles = null;
			if (!permissionFields.IsEmpty()) datasetAffiliatedRoles = await this._authorizationContentResolver.EffectiveContextRolesForDatasetOfUser(datas.Select(x => x.Id).Distinct().ToList());

			Dictionary<Guid, Model.Dataset.FeatureStatus> features = null;
			if (fields.HasField(nameof(Model.Dataset.Features))) features = await this.CollectDatasetFeaturesStatuses(new FieldSet(nameof(Model.Dataset.Features)), datas);

			List<Model.Dataset> models = new List<Model.Dataset>();
			foreach(Service.DataManagement.Model.Dataset d in datas ?? Enumerable.Empty<Service.DataManagement.Model.Dataset>())
			{
				Model.Dataset m = new Model.Dataset();
				if (fields.HasField(nameof(Model.Dataset.Id))) m.Id = d.Id;
				if (fields.HasField(nameof(Model.Dataset.Name))) m.Name = d.Name;
				if (fields.HasField(nameof(Model.Dataset.Size))) m.Size = d.Size;
				if (fields.HasField(nameof(Model.Dataset.EncodingFormat))) m.EncodingFormat = d.EncodingFormat;
				if (fields.HasField(nameof(Model.Dataset.Description))) m.Description = d.Description;
				if (fields.HasField(nameof(Model.Dataset.License))) m.License = d.License;
				if (fields.HasField(nameof(Model.Dataset.Url))) m.Url = d.Url;
				if (fields.HasField(nameof(Model.Dataset.Headline))) m.Headline = d.Headline;
				if (fields.HasField(nameof(Model.Dataset.Keywords))) m.Keywords = d.Keywords;
				if (fields.HasField(nameof(Model.Dataset.FieldOfScience))) m.FieldOfScience = d.FieldOfScience;
				if (fields.HasField(nameof(Model.Dataset.Language))) m.Language = d.Language;
				if (fields.HasField(nameof(Model.Dataset.Country))) m.Country = d.Country;
				if (fields.HasField(nameof(Model.Dataset.DatePublished))) m.DatePublished = d.DatePublished;
				if (fields.HasField(nameof(Model.Dataset.ProfileRaw))) m.ProfileRaw = d.ProfileRaw;
				if (fields.HasField(nameof(Model.Dataset.ArchivedAt))) m.ArchivedAt = d.ArchivedAt;
				if (fields.HasField(nameof(Model.Dataset.CiteAs))) m.CiteAs = d.CiteAs;
				if (fields.HasField(nameof(Model.Dataset.Status))) m.Status = d.Status;
				if (fields.HasField(nameof(Model.Dataset.Doi))) m.Doi = d.Doi;
				if (fields.HasField(nameof(Model.Dataset.UploadedBy))) m.UploadedBy = d.UploadedBy;
				if (fields.HasField(nameof(Model.Dataset.Features))) m.Features = features.ContainsKey(d.Id) ? features[d.Id] : null;
				if (!collectionFields.IsEmpty() && collectionMap != null && collectionMap.ContainsKey(d.Id)) m.Collections = collectionMap[d.Id];
				if (!permissionFields.IsEmpty() && datasetAffiliatedRoles != null && datasetAffiliatedRoles.ContainsKey(d.Id))
				{
					ISet<String> affiliatedPermissions = this._authorizationContentResolver.PermissionsOfContextRoles(datasetAffiliatedRoles[d.Id]);
					m.Permissions = permissionFields.Fields.ReduceToAssignedPermissions(affiliatedPermissions);
				}

				models.Add(m);
			}
			return models;
		}

		private async Task<Dictionary<Guid, List<Model.Collection>>> CollectCollections(IFieldSet fields, IEnumerable<Service.DataManagement.Model.Dataset> datas)
		{
			if (fields.IsEmpty() || !datas.Any()) return null;
			this._logger.Debug(new MapLogEntry("collecting").And("type", nameof(Model.Collection)).And("fields", fields).And("data", datas?.Count()));

			List<Data.DatasetCollection> datasetCollections = await this._queryFactory.Query<DatasetCollectionQuery>().DatasetIds(datas.Select(x => x.Id).Distinct().ToList()).DisableTracking().Authorize(this._authorize).CollectAsync();
			List<Guid> collectionIds = datasetCollections.Select(x=> x.CollectionId).Distinct().ToList();
			Dictionary<Guid, List<Guid>> collectionsOfDataset = datasetCollections.ToDictionaryOfList(x => x.DatasetId).ToDictionary(x => x.Key, x => x.Value.Select(y => y.CollectionId).ToList());

			List<Data.Collection> collections = await this._queryFactory.Query<CollectionQuery>().Ids(collectionIds).DisableTracking().Authorize(this._authorize).CollectAsync();
			IFieldSet clone = new FieldSet(fields.Fields).Ensure(nameof(Model.Collection.Id));
			List<Model.Collection> collectionModels = await this._builderFactory.Builder<CollectionBuilder>().Authorize(this._authorize).Build(clone, collections);
			Dictionary<Guid, Model.Collection> collectionMap = collectionModels.ToDictionary(x => x.Id.Value);

			Dictionary<Guid, List<Model.Collection>> itemMap = new Dictionary<Guid, List<Collection>>();
			foreach (KeyValuePair<Guid,List<Guid>> collectionsOfDatasetPair in collectionsOfDataset)
			{
				List<Model.Collection> colls = collectionsOfDatasetPair.Value.Where(x => collectionMap.ContainsKey(x)).Select(x => collectionMap[x]).ToList();
				itemMap.Add(collectionsOfDatasetPair.Key, colls);
			}

			if (!fields.HasField(nameof(Model.Collection.Id))) itemMap.SelectMany(x => x.Value).Where(x => x != null && x.Id.HasValue).ToList().ForEach(x => x.Id = null);

			return itemMap;

		}

		private async Task<Dictionary<Guid, Model.Dataset.FeatureStatus>> CollectDatasetFeaturesStatuses(IFieldSet fields, IEnumerable<Service.DataManagement.Model.Dataset> datas)
		{
			if (!datas.Any()) return null;
			this._logger.Debug(new MapLogEntry("collecting").And("type", nameof(Model.Dataset.FeatureStatus)).And("fields", fields).And("data", datas?.Count()));

			List<Guid> ids = datas.Select(x => x.Id).ToList();
			Task<HashSet<Guid>> recommenderTask = this.CollectInRecommender(ids);
			Task<HashSet<Guid>> packagingTask = this.CollectInPackaging(ids);
			Task<HashSet<Guid>> discoveryTask = this.CollectInCrossDatasetDiscovery(ids);
			await Task.WhenAll(recommenderTask, packagingTask, discoveryTask);

			HashSet<Guid> inRecommender = await recommenderTask;
			HashSet<Guid> inPackaging = await packagingTask;
			HashSet<Guid> inCrossDatasetDiscovery = await discoveryTask;

			HashSet<Guid> inDmm = datas.Where(x => String.Equals(x.Status, nameof(Common.Enum.DatasetState.Ready), StringComparison.OrdinalIgnoreCase)).Select(x => x.Id).ToHashSet();

			Dictionary<Guid, Model.Dataset.FeatureStatus> result = [];
			foreach (Service.DataManagement.Model.Dataset d in datas)
			{
				result.Add(d.Id, new Model.Dataset.FeatureStatus
				{
					Profiled = inDmm.Contains(d.Id),
					Recommendation = inRecommender?.Contains(d.Id),
					Packaged = inPackaging?.Contains(d.Id),
					CrossDatasetDiscovery = inCrossDatasetDiscovery?.Contains(d.Id),
				});
			}
			return result;
		}

		private async Task<HashSet<Guid>> CollectInRecommender(List<Guid> ids)
		{
			try { return await this._datasetRecommenderService.IsInRecommender(ids); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, new MapLogEntry("problem collecting dataset feature. skipping").And("service", nameof(UnderpinningServiceType.DatasetRecommender)).And("datasetIds", ids));
				return null;
			}
		}

		private async Task<HashSet<Guid>> CollectInPackaging(List<Guid> ids)
		{
			try { return await this._datasetPackagingService.IsInPackaging(ids); }
			catch (System.Exception ex)
			{
				this._logger.Error(ex, new MapLogEntry("problem collecting dataset feature. skipping").And("service", nameof(UnderpinningServiceType.DatasetPackaging)).And("datasetIds", ids));
				return null;
			}
		}

		private async Task<HashSet<Guid>> CollectInCrossDatasetDiscovery(List<Guid> ids)
		{
			try
			{
				List<Service.CrossDatasetDiscovery.Model.DatasetStatus> statuses = await this._crossDatasetDiscoveryService.IsInCrossDatasetDiscovery(ids);
				return statuses.Where(x => x.Status == DatasetIndexStatus.Available).Select(x => x.DatasetId).ToHashSet();
			}
			catch (System.Exception ex)
			{
				this._logger.Error(ex, new MapLogEntry("problem collecting dataset feature. skipping").And("service", nameof(UnderpinningServiceType.CrossDatasetDiscovery)).And("datasetIds", ids));
				return null;
			}
		}
	}
}

