using Cite.Tools.Validation;
using DataGEMS.Gateway.App.Common.Validation;
using DataGEMS.Gateway.App.ErrorCode;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Model
{
	public class UserProfile
	{
		public String UserId { get; set; }
		public String Name { get; set; }
		public String Surname { get; set; }
		public DateTime? DateOfBirth { get; set; }
		public String Email { get; set; }
		public String Affiliation { get; set; }
		public UserProfileLocation Location { get; set; }
		public Orcid Orcid { get; set; }
	}

	public class UserProfileLocation
	{
		public String City { get; set; }
		public String Country { get; set; }
	}

	public class UserProfilePersist
	{
		public DateTime? DateOfBirth { get; set; }
		public String Affiliation { get; set; }
		public UserProfileLocationPersist Location { get; set; }

		public class PersistValidator : BaseValidator<UserProfilePersist>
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

			protected override IEnumerable<ISpecification> Specifications(UserProfilePersist item)
			{
				return new ISpecification[]{
					//affiliation must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Affiliation))
						.FailOn(nameof(UserProfilePersist.Affiliation)).FailWith(this._localizer["validation_required", nameof(UserProfilePersist.Affiliation)]),
					//date of birth must not be in the future if set
					this.Spec()
						.If(() => item.DateOfBirth.HasValue)
						.Must(() => item.DateOfBirth.Value <= DateTime.UtcNow)
						.FailOn(nameof(UserProfilePersist.DateOfBirth)).FailWith(this._localizer["validation_invalidValue", nameof(UserProfilePersist.DateOfBirth)]),
					//location must be valid if set
					this.RefSpec()
						.If(() => item.Location != null)
						.On(nameof(UserProfilePersist.Location))
						.Over(item.Location)
						.Using(() => this._validatorFactory[typeof(UserProfileLocationPersist.PersistValidator)]),
				};
			}
		}
	}

	public class UserProfileLocationPersist
	{
		public String City { get; set; }
		public String Country { get; set; }

		public class PersistValidator : BaseValidator<UserProfileLocationPersist>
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

			protected override IEnumerable<ISpecification> Specifications(UserProfileLocationPersist item)
			{
				return new ISpecification[]{
					//city must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.City))
						.FailOn(nameof(UserProfileLocationPersist.City)).FailWith(this._localizer["validation_required", nameof(UserProfileLocationPersist.City)]),
					//country must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Country))
						.FailOn(nameof(UserProfileLocationPersist.Country)).FailWith(this._localizer["validation_required", nameof(UserProfileLocationPersist.Country)]),
				};
			}
		}
	}

	public class UserProfileOrcidPersist
	{
		public String Id { get; set; }

		public class PersistValidator : BaseValidator<UserProfileOrcidPersist>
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

			protected override IEnumerable<ISpecification> Specifications(UserProfileOrcidPersist item)
			{
				return new ISpecification[]{
					//id must always be set
					this.Spec()
						.Must(() => !this.IsEmpty(item.Id))
						.FailOn(nameof(UserProfileOrcidPersist.Id)).FailWith(this._localizer["validation_required", nameof(UserProfileOrcidPersist.Id)]),
				};
			}
		}
	}
}
