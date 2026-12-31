using Cite.Tools.Data.Query;
using Cite.Tools.Validation;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.Common.Validation;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Query;
using DataGEMS.Gateway.App.Service.DataManagement;
using Microsoft.Extensions.Localization;
using Swashbuckle.AspNetCore.Annotations;

namespace DataGEMS.Gateway.Api.Model.Lookup
{
	public class DatasetLookup : Cite.Tools.Data.Query.Lookup
	{
		[SwaggerSchema(description:"Limit lookup to items with specific ids. If set, the list of ids must not be empty")]
		public List<Guid> Ids { get; set; }
		[SwaggerSchema(description: "Exclude from the lookup items with specific ids. If set, the list of ids must not be empty")]
		public List<Guid> ExcludedIds { get; set; }
		[SwaggerSchema(description: "Limit lookup to items belonging to the specific collection ids. If set, the list of ids must not be empty")]
		public List<Guid> CollectionIds { get; set; }
		[SwaggerSchema(description: "Limit lookup to items with specific mime types. If set, the list of mime types must not be empty")]
		public List<String> MimeTypes { get; set; }
		[SwaggerSchema(description: "Limit lookup to items with specific state.")]
		public App.Common.Enum.DatasetState? State { get; set; }
		[SwaggerSchema(description: "Limit lookup to items whose name matches the pattern")]
		public String Like { get; set; }
		[SwaggerSchema(description: "Limit lookup to items belonging to the specific fields of science. If set, the list of fields of science must not be empty")]
		public List<string> FieldsOfScience { get; set; }
		[SwaggerSchema(description: "Limit lookup to items with specific license.")]
		public string License { get; set; }
		[SwaggerSchema(description: "Limit lookup to items uploaded by specific user, identified by their OIDC subject identifier.")]
		public string UploadedBy { get; set; }
		[SwaggerSchema(description: "Limit lookup to items published from this date onwards. Expected format is an ISO 8601 date (yyyy-MM-dd), interpreted as UTC.")]
		public DateTime? PublishedFrom { get; set; }
		[SwaggerSchema(description: "Limit lookup to items published up to this date. Expected format is an ISO 8601 date (yyyy-MM-dd), interpreted as UTC.")]
		public DateTime? PublishedTo { get; set; }
		[SwaggerSchema(description: "Limit lookup to items with a size of at least this many bytes (inclusive). If set, items that have no size are excluded from the results.")]
		public long? MinSizeBytes { get; set; }
		[SwaggerSchema(description: "Limit lookup to items with a size of at most this many bytes (inclusive). If set, items that have no size are excluded from the results.")]
		public long? MaxSizeBytes { get; set; }

		public DatasetHttpQuery Enrich(QueryFactory factory, int maximumPageSize)
		{
			DatasetHttpQuery query = factory.Query<DatasetHttpQuery>();

			if (this.Ids != null) query.Ids(this.Ids);
			if (this.ExcludedIds != null) query.ExcludedIds(this.ExcludedIds);
			if (this.CollectionIds != null) query.CollectionIds(this.CollectionIds);
			if (this.MimeTypes != null) query.MimeTypes(this.MimeTypes);
			if (this.FieldsOfScience != null) query.FieldsOfScience(this.FieldsOfScience);
			if (this.State != null) query.State(this.State.Value);
			if (!String.IsNullOrEmpty(this.Like)) query.Like(this.Like);
			if (!String.IsNullOrEmpty(this.License)) query.License(this.License);
			if (!String.IsNullOrEmpty(this.UploadedBy)) query.UploadedBy(this.UploadedBy);
			if (this.PublishedFrom != null) query.PublishedFrom(this.PublishedFrom.Value);
			if (this.PublishedTo != null) query.PublishedTo(this.PublishedTo.Value);
			if (this.MinSizeBytes != null) query.MinSizeBytes(this.MinSizeBytes.Value);
			if (this.MaxSizeBytes != null) query.MaxSizeBytes(this.MaxSizeBytes.Value);

			this.EnrichCommon(query);
			if (query.Page == null || query.Page.IsEmpty) query.Page = new Paging() { Offset = 0, Size = maximumPageSize };

			return query;
		}

		public class QueryValidator : BaseValidator<DatasetLookup>
		{
			public QueryValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<QueryValidator> logger,
				ErrorThesaurus errors, DataManagementHttpConfig dataManagementHttpConfig) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
				this._dataManagementHttpConfig = dataManagementHttpConfig;
			}

			private readonly DataManagementHttpConfig _dataManagementHttpConfig;
			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetLookup item)
			{
				return new ISpecification[]{
					//ids must be null or not empty
					this.Spec()
						.Must(() => !item.Ids.IsNotNullButEmpty())
						.FailOn(nameof(DatasetLookup.Ids)).FailWith(this._localizer["validation_setButEmpty", nameof(DatasetLookup.Ids)]),
					//ids must not contain an empty id
					this.Spec()
						.If(() => item.Ids != null)
						.Must(() => item.Ids.All(x => x != Guid.Empty))
						.FailOn(nameof(DatasetLookup.Ids)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetLookup.Ids)]),
					//excludedIds must be null or not empty
					this.Spec()
						.Must(() => !item.ExcludedIds.IsNotNullButEmpty())
						.FailOn(nameof(DatasetLookup.ExcludedIds)).FailWith(this._localizer["validation_setButEmpty", nameof(DatasetLookup.ExcludedIds)]),
					//excludedIds must not contain an empty id
					this.Spec()
						.If(() => item.ExcludedIds != null)
						.Must(() => item.ExcludedIds.All(x => x != Guid.Empty))
						.FailOn(nameof(DatasetLookup.ExcludedIds)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetLookup.ExcludedIds)]),
					//datasetIds must be null or not empty
					this.Spec()
						.Must(() => !item.CollectionIds.IsNotNullButEmpty())
						.FailOn(nameof(DatasetLookup.CollectionIds)).FailWith(this._localizer["validation_setButEmpty", nameof(DatasetLookup.CollectionIds)]),
					//collectionIds must not contain an empty id
					this.Spec()
						.If(() => item.CollectionIds != null)
						.Must(() => item.CollectionIds.All(x => x != Guid.Empty))
						.FailOn(nameof(DatasetLookup.CollectionIds)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetLookup.CollectionIds)]),
					//MimeTypes must be null or not empty
					this.Spec()
						.Must(() => !item.MimeTypes.IsNotNullButEmpty())
						.FailOn(nameof(DatasetLookup.MimeTypes)).FailWith(this._localizer["validation_setButEmpty", nameof(DatasetLookup.MimeTypes)]),
					//FieldsOfScience must be null or not empty
					this.Spec()
						.Must(() => !item.FieldsOfScience.IsNotNullButEmpty())
						.FailOn(nameof(DatasetLookup.FieldsOfScience)).FailWith(this._localizer["validation_setButEmpty", nameof(DatasetLookup.FieldsOfScience)]),
					//publishedFrom must not be after publishedTo
					this.Spec()
						.If(() => item.PublishedFrom.HasValue && item.PublishedTo.HasValue)
						.Must(() => item.PublishedFrom.Value.Date <= item.PublishedTo.Value.Date)
						.FailOn(nameof(DatasetLookup.PublishedFrom)).FailWith(this._localizer["validation_fromAfterTo", nameof(DatasetLookup.PublishedFrom), nameof(DatasetLookup.PublishedTo)]),
					//minSizeBytes must not be negative
					this.Spec()
						.If(() => item.MinSizeBytes.HasValue)
						.Must(() => item.MinSizeBytes.Value >= 0)
						.FailOn(nameof(DatasetLookup.MinSizeBytes)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetLookup.MinSizeBytes)]),
					//maxSizeBytes must not be negative
					this.Spec()
						.If(() => item.MaxSizeBytes.HasValue)
						.Must(() => item.MaxSizeBytes.Value >= 0)
						.FailOn(nameof(DatasetLookup.MaxSizeBytes)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetLookup.MaxSizeBytes)]),
					//minSizeBytes must not be greater than maxSizeBytes
					this.Spec()
						.If(() => item.MinSizeBytes.HasValue && item.MaxSizeBytes.HasValue)
						.Must(() => item.MinSizeBytes.Value <= item.MaxSizeBytes.Value)
						.FailOn(nameof(DatasetLookup.MinSizeBytes)).FailWith(this._localizer["validation_minGreaterThanMax", nameof(DatasetLookup.MinSizeBytes), nameof(DatasetLookup.MaxSizeBytes)]),
					//paging without ordering not supported
					this.Spec()
						.If(()=> item.Page != null && !item.Page.IsEmpty)
						.Must(() => item.Order != null && !item.Order.IsEmpty)
						.FailOn(nameof(DatasetLookup.Page)).FailWith(this._localizer["validation_pagingWithoutOrdering"]),
					//page size of more than 100 is not allowed
					this.Spec()
						.If(()=> item.Page != null && !item.Page.IsEmpty)
						.Must(() => item.Page.Size <= _dataManagementHttpConfig.MaximumDatasetQueryPageSize)
						.FailOn(nameof(DatasetLookup.Page)).FailWith(this._localizer["validation_pageSizeTooLarge", _dataManagementHttpConfig.MaximumDatasetQueryPageSize])
				};
			}
		}
	}
}
