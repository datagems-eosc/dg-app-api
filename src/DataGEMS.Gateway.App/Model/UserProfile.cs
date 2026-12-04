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
		public UserProfileOrcid Orcid { get; set; }
	}

	public class UserProfileLocation
	{
		public String City { get; set; }
		public String Country { get; set; }
	}

	public class UserProfileOrcid
	{
		public String Id { get; set; }
		public List<UserProfileOrcidKeyword> Keywords { get; set; }
		public List<UserProfileOrcidPublication> Publications { get; set; }
	}

	public class UserProfileOrcidKeyword
	{
		public String Value { get; set; }
		public DateTime? AddedAt { get; set; }
		public DateTime? LastSeenAt { get; set; }
	}

	public class UserProfileOrcidPublication
	{
		public String Title { get; set; }
		public String Doi { get; set; }
		public String Journal { get; set; }
		public int? Year { get; set; }
		public List<UserProfileOrcidPublicationAuthor> Authors { get; set; }
	}

	public class UserProfileOrcidPublicationAuthor
	{
		public String FullName { get; set; }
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
}
