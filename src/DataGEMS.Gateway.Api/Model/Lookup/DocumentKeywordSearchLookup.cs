using Cite.Tools.Validation;
using DataGEMS.Gateway.App.Common.Validation;
using DataGEMS.Gateway.App.ErrorCode;
using Microsoft.Extensions.Localization;
using Swashbuckle.AspNetCore.Annotations;

namespace DataGEMS.Gateway.Api.Model.Lookup
{
	public class DocumentKeywordSearchLookup
	{
		[SwaggerSchema(description: "The dataset whose documents will be searched")]
		public Guid? DatasetId { get; set; }
		[SwaggerSchema(description: "The file objects of the dataset to search in")]
		public List<Guid> FileObjectIds { get; set; }
		[SwaggerSchema(description: "The candidate keywords to search for")]
		public List<string> CandidateKeywords { get; set; }
		[SwaggerSchema(description: "The maximum number of results to return")]
		public int? TopResultsReturned { get; set; }
		[SwaggerSchema(description: "The conversation handling options")]
		public ConversationOptions ConversationOptions { get; set; }

		public App.Model.GenericDocumentKeywordSearch ToSearch()
		{
			return new App.Model.GenericDocumentKeywordSearch
			{
				DatasetId = this.DatasetId,
				FileObjectIds = this.FileObjectIds,
				CandidateKeywords = this.CandidateKeywords,
				TopResultsReturned = this.TopResultsReturned,
			};
		}

		public class DocumentKeywordSearchLookupValidator : BaseValidator<DocumentKeywordSearchLookup>
		{
			public DocumentKeywordSearchLookupValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<DocumentKeywordSearchLookupValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DocumentKeywordSearchLookup item)
			{
				return [
					//dataset id must always be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.DatasetId))
						.FailOn(nameof(DocumentKeywordSearchLookup.DatasetId))
						.FailWith(this._localizer["validation_required", nameof(DocumentKeywordSearchLookup.DatasetId)]),
					//file object ids must not be null or empty
					this.Spec()
						.Must(() => item.FileObjectIds != null && item.FileObjectIds.Any())
						.FailOn(nameof(DocumentKeywordSearchLookup.FileObjectIds))
						.FailWith(this._localizer["validation_required", nameof(DocumentKeywordSearchLookup.FileObjectIds)]),
					//fileObjectIds must not contain an empty id
					this.Spec()
						.If(() => item.FileObjectIds != null)
						.Must(() => item.FileObjectIds.All(x => x != Guid.Empty))
						.FailOn(nameof(DocumentKeywordSearchLookup.FileObjectIds))
						.FailWith(this._localizer["validation_invalidValue", nameof(DocumentKeywordSearchLookup.FileObjectIds)]),
					//candidate keywords must not be null or empty
					this.Spec()
						.Must(() => item.CandidateKeywords != null && item.CandidateKeywords.Any())
						.FailOn(nameof(DocumentKeywordSearchLookup.CandidateKeywords))
						.FailWith(this._localizer["validation_required", nameof(DocumentKeywordSearchLookup.CandidateKeywords)]),
					//top results returned must be a positive integer if set
					this.Spec()
						.Must(() => !item.TopResultsReturned.HasValue || item.TopResultsReturned > 0)
						.FailOn(nameof(DocumentKeywordSearchLookup.TopResultsReturned))
						.FailWith(this._localizer["validation_positive_integer", nameof(DocumentKeywordSearchLookup.TopResultsReturned)]),
					//conversation options must be valid if set
					this.RefSpec()
						.If(() => item.ConversationOptions != null)
						.On(nameof(DocumentKeywordSearchLookup.ConversationOptions))
						.Over(item.ConversationOptions)
						.Using(()=>_validatorFactory[typeof(ConversationOptions.ConversationOptionsValidator)]),
				];
			}
		}
	}
}
