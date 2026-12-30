using Cite.Tools.Validation;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.Common.Validation;
using DataGEMS.Gateway.App.ErrorCode;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using System.ComponentModel;

namespace DataGEMS.Gateway.App.Model
{
	public class Dataset
	{
		[Description("The services in which the dataset is available. A missing flag means that its service could not be asked, so the value is unknown")]
		public class FeatureStatus
		{
			public bool? Profiled { get; set; }
			public bool? Packaged { get; set; }
			public bool? Recommendation { get; set; }
			public bool? CrossDatasetDiscovery { get; set; }
		}

		public Guid? Id { get; set; }
		public String Name { get; set; }
		public String Description { get; set; }
		public String License { get; set; }
		public String Url { get; set; }
		public String Headline { get; set; }
		public List<String> Keywords { get; set; }
		public List<String> FieldOfScience { get; set; }
		public List<String> Language { get; set; }
		public List<String> Country { get; set; }
		public DateOnly? DatePublished { get; set; }
		public string ArchivedAt { get; set; }
		public string CiteAs { get; set; }
		public Object ProfileRaw { get; set; }
		public String Status { get; set; }
		public string Doi { get; set; }
		public List<Model.Collection> Collections { get; set; }
		public List<String> Permissions { get; set; }
		public FeatureStatus Features { get; set; }
		public long? Size { get; set; }
		public List<String> EncodingFormat { get; set; }
		public string UploadedBy { get; set; }
	}

	public class DatasetPersist
	{
		public Guid? Id { get; set; }
		public String Name { get; set; }
		public String Description { get; set; }
		public String License { get; set; }
		public String Url { get; set; }
		public String Headline { get; set; }
		public List<String> Keywords { get; set; }
		public List<String> FieldOfScience { get; set; }
		public List<String> Language { get; set; }
		public List<String> Country { get; set; }
		public DateOnly? DatePublished { get; set; }
		public List<DataLocation> DataLocations { get; set; }
		public string CiteAs { get; set; }
		public string Doi { get; set; }

		public class OnboardValidator : BaseValidator<DatasetPersist>
		{
			public OnboardValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<OnboardValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetPersist item)
			{
				return new ISpecification[]{
					//id must not be set-1
					this.Spec()
						.Must(() => !this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetPersist.Id)).FailWith(this._localizer["validation_overPosting", nameof(DatasetPersist.Id)]),
					//name must always be set-1
					this.Spec()
						.Must(() => !this.IsEmpty(item.Name))
						.FailOn(nameof(DatasetPersist.Name)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Name)]),
					//description must always be set-1
					this.Spec()
						.Must(() => !this.IsEmpty(item.Description))
						.FailOn(nameof(DatasetPersist.Description)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Description)]),
					//License must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.License))
						.FailOn(nameof(DatasetPersist.License)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.License)]),
					//Headline must always be set-1
					this.Spec()
						.Must(() => !this.IsEmpty(item.Headline))
						.FailOn(nameof(DatasetPersist.Headline)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Headline)]),
					//Keywords must always be set-1
					this.Spec()
						.Must(() => item.Keywords != null && item.Keywords.Count > 0)
						.FailOn(nameof(DatasetPersist.Keywords)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Keywords)]),
					//FieldOfScience must always be set-1
					this.Spec()
						.Must(() => item.FieldOfScience != null && item.FieldOfScience.Count > 0)
						.FailOn(nameof(DatasetPersist.FieldOfScience)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.FieldOfScience)]),
					//DatePublished must always be set
					this.Spec()
						.Must(() => item.DatePublished.HasValue)
						.FailOn(nameof(DatasetPersist.DatePublished)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.DatePublished)]),
					//country must always be set
					this.Spec()
						.Must(() => item.Country != null && item.Country.Count > 0)
						.FailOn(nameof(DatasetPersist.Country)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Country)]),
					//countries given must be exactly one
					this.Spec()
						.Must(() => item.Country != null && item.Country.Count == 1)
						.FailOn(nameof(DatasetPersist.Country)).FailWith(this._localizer["validation_exactlyOneCountry"]),
					//data location must be set
					this.Spec()
						.Must(() => item.DataLocations != null && item.DataLocations.Count > 0)
						.FailOn(nameof(DatasetPersist.DataLocations)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.DataLocations)]),
					//data locations must not contain null items
					this.Spec()
						.If(() => item.DataLocations != null)
						.Must(() => item.DataLocations.All(x => x != null))
						.FailOn(nameof(DatasetPersist.DataLocations)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetPersist.DataLocations)]),
					//data location must be valid
					this.NavSpec()
						.If(() => item.DataLocations != null)
						.On(nameof(DatasetPersist.DataLocations))
						.Over(item.DataLocations)
						.Using(()=>_validatorFactory[typeof(DataLocationValidator)]),
					//if data location is Staged, it must be only one
					this.Spec()
						.If(() => item.DataLocations != null && item.DataLocations.Any(x => x != null && x.Kind == DataLocationKind.Staged))
						.Must(() => item.DataLocations.Count() == 1)
						.FailOn(nameof(DatasetPersist.DataLocations)).FailWith(this._localizer["validation_onlyOneStagedDataStore"]),
				};
			}
		}

		public class PersistValidator : BaseValidator<DatasetPersist>
		{
			public PersistValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<PersistValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetPersist item)
			{
				return new ISpecification[]{
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetPersist.Id)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Id)]),
					//name must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Name))
						.FailOn(nameof(DatasetPersist.Name)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Name)]),
					//description must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Description))
						.FailOn(nameof(DatasetPersist.Description)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Description)]),
					//License must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.License))
						.FailOn(nameof(DatasetPersist.License)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.License)]),
					//Headline must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Headline))
						.FailOn(nameof(DatasetPersist.Headline)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Headline)]),
					//Keywords must always be set
					this.Spec()
						.Must(() => item.Keywords != null && item.Keywords.Count > 0)
						.FailOn(nameof(DatasetPersist.Keywords)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.Keywords)]),
					//FieldOfScience must always be set
					this.Spec()
						.Must(() => item.FieldOfScience != null && item.FieldOfScience.Count > 0)
						.FailOn(nameof(DatasetPersist.FieldOfScience)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.FieldOfScience)]),
					//DatePublished must always be set
					this.Spec()
						.Must(() => item.DatePublished.HasValue)
						.FailOn(nameof(DatasetPersist.DatePublished)).FailWith(this._localizer["validation_required", nameof(DatasetPersist.DatePublished)]),
					//data location must not set
					this.Spec()
						.Must(() => item.DataLocations == null)
						.FailOn(nameof(DatasetPersist.DataLocations)).FailWith(this._localizer["validation_overPosting", nameof(DatasetPersist.DataLocations)]),
				};
			}
		}
	}

	public class DatasetProfiling
	{
		public Guid? Id { get; set; }
		public DataStoreKind? DataStoreKind { get; set; }
		public string DatabaseName { get; set; }


		public class ProfilingValidator : BaseValidator<DatasetProfiling>
		{
			public ProfilingValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<ProfilingValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetProfiling item)
			{
				return [
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetProfiling.Id)).FailWith(this._localizer["validation_required", nameof(DatasetProfiling.Id)]),
					//DataStoreKind must always be set
					this.Spec()
						.Must(() => item.DataStoreKind.HasValue)
						.FailOn(nameof(DatasetProfiling.DataStoreKind)).FailWith(this._localizer["validation_required", nameof(DatasetProfiling.DataStoreKind)]),
				];
			}
		}
	}


	public class DatasetLinkingReport
	{
		public Guid? Id { get; set; }

		public class LinkingReportValidator : BaseValidator<DatasetLinkingReport>
		{
			public LinkingReportValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<LinkingReportValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetLinkingReport item)
			{
				return [
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetLinkingReport.Id)).FailWith(this._localizer["validation_required", nameof(DatasetLinkingReport.Id)]),
				];
			}
		}
	}

	public class DatasetPackaging
	{
		public Guid? Id { get; set; }

		public class PackagingValidator : BaseValidator<DatasetPackaging>
		{
			public PackagingValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<PackagingValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetPackaging item)
			{
				return [
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetPackaging.Id)).FailWith(this._localizer["validation_required", nameof(DatasetPackaging.Id)]),
				];
			}
		}
	}

	public class DatasetRecommendationRegistering
	{
		public Guid? Id { get; set; }

		public class RecommendationRegisteringValidator : BaseValidator<DatasetRecommendationRegistering>
		{
			public RecommendationRegisteringValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<RecommendationRegisteringValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetRecommendationRegistering item)
			{
				return [
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetRecommendationRegistering.Id)).FailWith(this._localizer["validation_required", nameof(DatasetRecommendationRegistering.Id)]),
				];
			}
		}
	}

	public class DatasetCddIngest
	{
		public Guid? Id { get; set; }

		public class CddIngestValidator : BaseValidator<DatasetCddIngest>
		{
			public CddIngestValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<CddIngestValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetCddIngest item)
			{
				return [
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetCddIngest.Id)).FailWith(this._localizer["validation_required", nameof(DatasetCddIngest.Id)]),
				];
			}
		}
	}

	/// <summary>
	/// The full top-level metadata of a dataset to apply through the metadata update process: every field carries
	/// either its current value or the changed one. The fields required on onboarding are required here too;
	/// Language, CiteAs and Url are optional on onboarding, so they may be empty, which clears the stored value.
	/// </summary>
	public class DatasetMetadataUpdate
	{
		public Guid? Id { get; set; }
		public String Name { get; set; }
		public String Headline { get; set; }
		public String Description { get; set; }
		public List<String> Keywords { get; set; }
		public String License { get; set; }
		public List<String> FieldOfScience { get; set; }
		public List<String> Language { get; set; }
		public List<String> Country { get; set; }
		public String CiteAs { get; set; }
		public String Url { get; set; }

		public class MetadataUpdateValidator : BaseValidator<DatasetMetadataUpdate>
		{
			public MetadataUpdateValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<MetadataUpdateValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}

			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;

			protected override IEnumerable<ISpecification> Specifications(DatasetMetadataUpdate item)
			{
				return [
					//id must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id))
						.FailOn(nameof(DatasetMetadataUpdate.Id)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.Id)]),
					//name must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Name))
						.FailOn(nameof(DatasetMetadataUpdate.Name)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.Name)]),
					//headline must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Headline))
						.FailOn(nameof(DatasetMetadataUpdate.Headline)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.Headline)]),
					//description must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Description))
						.FailOn(nameof(DatasetMetadataUpdate.Description)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.Description)]),
					//license must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.License))
						.FailOn(nameof(DatasetMetadataUpdate.License)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.License)]),
					//keywords must always be set
					this.Spec()
						.Must(() => item.Keywords != null && item.Keywords.Count > 0)
						.FailOn(nameof(DatasetMetadataUpdate.Keywords)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.Keywords)]),
					//fields of science must always be set
					this.Spec()
						.Must(() => item.FieldOfScience != null && item.FieldOfScience.Count > 0)
						.FailOn(nameof(DatasetMetadataUpdate.FieldOfScience)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.FieldOfScience)]),
					//country must always be set
					this.Spec()
						.Must(() => item.Country != null && item.Country.Count > 0)
						.FailOn(nameof(DatasetMetadataUpdate.Country)).FailWith(this._localizer["validation_required", nameof(DatasetMetadataUpdate.Country)]),
					//countries given must be exactly one, as on onboarding
					this.Spec()
						.If(() => item.Country != null && item.Country.Count > 0)
						.Must(() => item.Country.Count == 1)
						.FailOn(nameof(DatasetMetadataUpdate.Country)).FailWith(this._localizer["validation_exactlyOneCountry"]),
					//url, if given, must be an absolute http(s) uri, as the workflows expect one
					this.Spec()
						.If(() => !this.IsEmpty(item.Url))
						.Must(() => IsHttpUrl(item.Url))
						.FailOn(nameof(DatasetMetadataUpdate.Url)).FailWith(this._localizer["validation_invalidValue", nameof(DatasetMetadataUpdate.Url)]),
				];
			}

			private static Boolean IsHttpUrl(String value)
			{
				return Uri.TryCreate(value, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
			}
		}
	}

	public class DatasetLinkingRefinement
	{
		public Guid? Id1 { get; set; }
		public Guid? Id2 { get; set; }

		public decimal? KeywordContribution { get; set; }
		public decimal? HeadlineContribution { get; set; }
		public decimal? DescriptionContribution { get; set; }
		public decimal? PairSimilarityThreshold { get; set; }

		public class LinkingRefinementValidator : BaseValidator<DatasetLinkingRefinement>
		{
			public LinkingRefinementValidator(
				IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> localizer,
				ValidatorFactory validatorFactory,
				ILogger<LinkingRefinementValidator> logger,
				ErrorThesaurus errors) : base(validatorFactory, logger, errors)
			{
				this._localizer = localizer;
			}
			private readonly IStringLocalizer<DataGEMS.Gateway.Resources.MySharedResources> _localizer;
			protected override IEnumerable<ISpecification> Specifications(DatasetLinkingRefinement item)
			{
				return [
					//dataset ids must be set
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id1))
						.FailOn(nameof(DatasetLinkingRefinement.Id1)).FailWith(this._localizer["validation_required", nameof(DatasetLinkingRefinement.Id1)]),
					this.Spec()
						.Must(() => this.IsValidGuid(item.Id2))
						.FailOn(nameof(DatasetLinkingRefinement.Id2)).FailWith(this._localizer["validation_required", nameof(DatasetLinkingRefinement.Id2)]),
					// contribution values must be equal to or greater than 0, if set
					this.Spec()
						.If(() => item.KeywordContribution != null)
						.Must(() => item.KeywordContribution >= 0)
						.FailOn(nameof(DatasetLinkingRefinement.KeywordContribution)).FailWith(this._localizer["validation_nonNegativeIfSet", nameof(DatasetLinkingRefinement.KeywordContribution)]),
					this.Spec()
						.If(() => item.HeadlineContribution != null)
						.Must(() => item.HeadlineContribution >= 0)
						.FailOn(nameof(DatasetLinkingRefinement.HeadlineContribution)).FailWith(this._localizer["validation_nonNegativeIfSet", nameof(DatasetLinkingRefinement.HeadlineContribution)]),
					this.Spec()
						.If(() => item.DescriptionContribution != null)
						.Must(() => item.DescriptionContribution >= 0)
						.FailOn(nameof(DatasetLinkingRefinement.DescriptionContribution)).FailWith(this._localizer["validation_nonNegativeIfSet", nameof(DatasetLinkingRefinement.DescriptionContribution)]),
					// pair similarity threshold must be between 0 and 100 if set
					this.Spec()
						.If(() => item.PairSimilarityThreshold != null)
						.Must(() => item.PairSimilarityThreshold >= 0 && item.PairSimilarityThreshold <= 100)
						.FailOn(nameof(DatasetLinkingRefinement.PairSimilarityThreshold)).FailWith(this._localizer["validation_rangeIfSet", nameof(DatasetLinkingRefinement.PairSimilarityThreshold), 0, 100])
				];
			}
		}
	}

}
