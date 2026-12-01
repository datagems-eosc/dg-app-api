using Cite.Tools.Validation;
using DataGEMS.Gateway.App.Common.Validation;
using DataGEMS.Gateway.App.ErrorCode;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Model
{
	public class GenericDocumentKeywordSearch
	{
		//GOTCHA: Any changes to this model should cause the version to change
		public static string ModelVersion = "V1";
		public Guid? DatasetId { get; set; }
		public List<Guid> FileObjectIds { get; set; }
		public List<string> CandidateKeywords { get; set; }
		public int? TopResultsReturned { get; set; }

		public class Validator : BaseValidator<GenericDocumentKeywordSearch>
		{
			public Validator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<Validator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}
			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;
			protected override IEnumerable<ISpecification> Specifications(GenericDocumentKeywordSearch item)
			{
				return [
					//dataset Id must always be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.DatasetId))
						.FailOn(nameof(GenericDocumentKeywordSearch.DatasetId)).FailWith(this._localizer["validation_required", nameof(GenericDocumentKeywordSearch.DatasetId)]),
					//FileObjectIds must not be null or empty
					this.Spec()
						.Must(() => item.FileObjectIds != null && item.FileObjectIds.Any())
						.FailOn(nameof(GenericDocumentKeywordSearch.FileObjectIds)).FailWith(this._localizer["validation_required", nameof(GenericDocumentKeywordSearch.FileObjectIds)]),
					//CandidateKeywords must not be null or empty
					this.Spec()
						.Must(() => item.CandidateKeywords != null && item.CandidateKeywords.Any())
						.FailOn(nameof(GenericDocumentKeywordSearch.CandidateKeywords)).FailWith(this._localizer["validation_required", nameof(GenericDocumentKeywordSearch.CandidateKeywords)]),
					//TopResultsReturned must be a positive integer if set
					this.Spec()
						.Must(() => !item.TopResultsReturned.HasValue || item.TopResultsReturned > 0)
						.FailOn(nameof(GenericDocumentKeywordSearch.TopResultsReturned)).FailWith(this._localizer["validation_positive_integer", nameof(GenericDocumentKeywordSearch.TopResultsReturned)]),
				];
			}
		}
	}
}
