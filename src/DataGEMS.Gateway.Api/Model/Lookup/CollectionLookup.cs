using Cite.Tools.Data.Query;
using Cite.Tools.Validation;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.Common.Validation;
using DataGEMS.Gateway.App.ErrorCode;
using DataGEMS.Gateway.App.Query;
using Microsoft.Extensions.Localization;
using Swashbuckle.AspNetCore.Annotations;

namespace DataGEMS.Gateway.Api.Model.Lookup
{
	public class CollectionLookup : Cite.Tools.Data.Query.Lookup
	{
		[SwaggerSchema(description: "Limit lookup to items with specific ids. If set, the list of ids must not be empty")]
		public List<Guid> Ids { get; set; }
		[SwaggerSchema(description: "Exclude from the lookup items with specific ids. If set, the list of ids must not be empty")]
		public List<Guid> ExcludedIds { get; set; }
		[SwaggerSchema(description: "Limit lookup to items containing the specific dataset ids. If set, the list of ids must not be empty")]
		public List<Guid> DatasetIds { get; set; }
		[SwaggerSchema(description: "Limit lookup to items whose name matches the pattern")]
		public String Like { get; set; }
		[SwaggerSchema(description: "Limit lookup to items that the provided user has explicit access kind. If set, the list of values must not be empty")]
		public List<String> ContextRoles { get; set; }
		[SwaggerSchema(description: "Limit lookup to items that the provided user has explicit access kind. This should only be set in combination with ContextRoles. If left empty, the current user is used")]
		public String ContextRoleSubjectId { get; set; }
		[SwaggerSchema(description: "Limit lookup to items on which the current user holds any of the specified permissions, either globally or through context grants. If set, the list of values must not be empty")]
		public List<String> Permissions { get; set; }

		public CollectionQuery Enrich(QueryFactory factory)
		{
			CollectionQuery query = factory.Query<CollectionQuery>();

			if (this.Ids != null) query.Ids(this.Ids);
			if (this.ExcludedIds != null) query.ExcludedIds(this.ExcludedIds);
			if (this.DatasetIds != null) query.DatasetIds(this.DatasetIds);
			if (!String.IsNullOrEmpty(this.Like)) query.Like(this.Like);
			if (this.ContextRoles != null) query.ContextRolesInMemory(this.ContextRoles);
			if (!String.IsNullOrEmpty(this.ContextRoleSubjectId)) query.ContextRoleSubjectIdInMemory(this.ContextRoleSubjectId);
			if (this.Permissions != null) query.Permissions(this.Permissions);

			this.EnrichCommon(query);

			return query;
		}

		public class QueryValidator : BaseValidator<CollectionLookup>
		{
			public QueryValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<QueryValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(CollectionLookup item)
			{
				return new ISpecification[]{
					//ids must be null or not empty
					this.Spec()
						.Must(() => !item.Ids.IsNotNullButEmpty())
						.FailOn(nameof(CollectionLookup.Ids)).FailWith(this._localizer["validation_setButEmpty", nameof(CollectionLookup.Ids)]),
					//ids must not contain an empty id
					this.Spec()
						.If(() => item.Ids != null)
						.Must(() => item.Ids.All(x => x != Guid.Empty))
						.FailOn(nameof(CollectionLookup.Ids)).FailWith(this._localizer["validation_invalidValue", nameof(CollectionLookup.Ids)]),
					//excludedIds must be null or not empty
					this.Spec()
						.Must(() => !item.ExcludedIds.IsNotNullButEmpty())
						.FailOn(nameof(CollectionLookup.ExcludedIds)).FailWith(this._localizer["validation_setButEmpty", nameof(CollectionLookup.ExcludedIds)]),
					//excludedIds must not contain an empty id
					this.Spec()
						.If(() => item.ExcludedIds != null)
						.Must(() => item.ExcludedIds.All(x => x != Guid.Empty))
						.FailOn(nameof(CollectionLookup.ExcludedIds)).FailWith(this._localizer["validation_invalidValue", nameof(CollectionLookup.ExcludedIds)]),
					//datasetIds must be null or not empty
					this.Spec()
						.Must(() => !item.DatasetIds.IsNotNullButEmpty())
						.FailOn(nameof(CollectionLookup.DatasetIds)).FailWith(this._localizer["validation_setButEmpty", nameof(CollectionLookup.DatasetIds)]),
					//datasetIds must not contain an empty id
					this.Spec()
						.If(() => item.DatasetIds != null)
						.Must(() => item.DatasetIds.All(x => x != Guid.Empty))
						.FailOn(nameof(CollectionLookup.DatasetIds)).FailWith(this._localizer["validation_invalidValue", nameof(CollectionLookup.DatasetIds)]),
					//contextRoles must be null or not empty
					this.Spec()
						.Must(() => !item.ContextRoles.IsNotNullButEmpty())
						.FailOn(nameof(CollectionLookup.ContextRoles)).FailWith(this._localizer["validation_setButEmpty", nameof(CollectionLookup.ContextRoles)]),
					//contextRoleSubjectId must be set only if ContextRoles is set
					this.Spec()
						.If(() => item.ContextRoles == null || item.ContextRoles.Count == 0)
						.Must(() => String.IsNullOrEmpty(item.ContextRoleSubjectId))
						.FailOn(nameof(CollectionLookup.ContextRoleSubjectId)).FailWith(this._localizer["validation_overPosting"]),
					//permissions must be null or not empty
					this.Spec()
						.Must(() => !item.Permissions.IsNotNullButEmpty())
						.FailOn(nameof(CollectionLookup.Permissions)).FailWith(this._localizer["validation_setButEmpty", nameof(CollectionLookup.Permissions)]),
					//paging without ordering not supported
					this.Spec()
						.If(()=> item.Page != null && !item.Page.IsEmpty)
						.Must(() => item.Order != null && !item.Order.IsEmpty)
						.FailOn(nameof(CollectionLookup.Page)).FailWith(this._localizer["validation_pagingWithoutOrdering"]),
				};
			}
		}
	}
}
