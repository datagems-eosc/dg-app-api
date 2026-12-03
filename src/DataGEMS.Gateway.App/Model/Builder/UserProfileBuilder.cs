using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.Authorization;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Model.Builder
{
	public class UserProfileBuilder : Builder<UserProfile, Service.UserProfiler.Model.UserProfileResponse>
	{
		private readonly QueryFactory _queryFactory;
		private readonly BuilderFactory _builderFactory;

		private AuthorizationFlags _authorize { get; set; } = AuthorizationFlags.None;

		public UserProfileBuilder(
			QueryFactory queryFactory,
			BuilderFactory builderFactory,
			ILogger<UserProfileBuilder> logger) : base(logger)
		{
			this._queryFactory = queryFactory;
			this._builderFactory = builderFactory;
		}

		public UserProfileBuilder Authorize(AuthorizationFlags flags) { this._authorize = flags; return this; }

		public override Task<List<UserProfile>> Build(IFieldSet fields, IEnumerable<Service.UserProfiler.Model.UserProfileResponse> datas)
		{
			this._logger.Debug(new MapLogEntry("building").And("type", nameof(Service.UserProfiler.Model.UserProfileResponse)).And("fields", fields).And("dataCount", datas?.Count()));
			if (fields == null || fields.IsEmpty()) return Task.FromResult(Enumerable.Empty<UserProfile>().ToList());

			IFieldSet locationFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfile.Location)));
			IFieldSet orcidFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfile.Orcid)));

			List<UserProfile> models = new List<UserProfile>();
			foreach (Service.UserProfiler.Model.UserProfileResponse d in datas ?? new List<Service.UserProfiler.Model.UserProfileResponse>())
			{
				UserProfile m = new UserProfile();

				if (fields.HasField(nameof(UserProfile.UserId))) m.UserId = d.UserId;
				if (fields.HasField(nameof(UserProfile.Name))) m.Name = d.Name;
				if (fields.HasField(nameof(UserProfile.Surname))) m.Surname = d.Surname;
				if (fields.HasField(nameof(UserProfile.DateOfBirth))) m.DateOfBirth = d.DateOfBirth;
				if (fields.HasField(nameof(UserProfile.Email))) m.Email = d.Email;
				if (fields.HasField(nameof(UserProfile.Affiliation))) m.Affiliation = d.Affiliation;
				if (!locationFields.IsEmpty() && d.Location != null) m.Location = this.BuildLocation(locationFields, d.Location);
				if (!orcidFields.IsEmpty() && d.Orcid != null) m.Orcid = this.BuildOrcid(orcidFields, d.Orcid);

				models.Add(m);
			}
			return Task.FromResult(models);
		}

		private UserProfileLocation BuildLocation(IFieldSet fields, Service.UserProfiler.Model.UserProfileResponse.LocationInfo item)
		{
			UserProfileLocation m = new UserProfileLocation();
			if (fields.HasField(nameof(UserProfileLocation.City))) m.City = item.City;
			if (fields.HasField(nameof(UserProfileLocation.Country))) m.Country = item.Country;
			return m;
		}

		private UserProfileOrcid BuildOrcid(IFieldSet fields, Service.UserProfiler.Model.UserProfileResponse.OrcidInfo item)
		{
			IFieldSet keywordFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfileOrcid.Keywords)));
			IFieldSet publicationFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfileOrcid.Publications)));

			UserProfileOrcid m = new UserProfileOrcid();
			if (fields.HasField(nameof(UserProfileOrcid.Id))) m.Id = item.Id;
			if (!keywordFields.IsEmpty() && item.Keywords != null) m.Keywords = item.Keywords.Select(x => this.BuildKeyword(keywordFields, x)).ToList();
			if (!publicationFields.IsEmpty() && item.Publications != null) m.Publications = item.Publications.Select(x => this.BuildPublication(publicationFields, x)).ToList();
			return m;
		}

		private UserProfileOrcidKeyword BuildKeyword(IFieldSet fields, Service.UserProfiler.Model.UserProfileResponse.Keyword item)
		{
			UserProfileOrcidKeyword m = new UserProfileOrcidKeyword();
			if (fields.HasField(nameof(UserProfileOrcidKeyword.Value))) m.Value = item.Value;
			if (fields.HasField(nameof(UserProfileOrcidKeyword.AddedAt))) m.AddedAt = item.AddedAt;
			if (fields.HasField(nameof(UserProfileOrcidKeyword.LastSeenAt))) m.LastSeenAt = item.LastSeenAt;
			return m;
		}

		private UserProfileOrcidPublication BuildPublication(IFieldSet fields, Service.UserProfiler.Model.UserProfileResponse.Publication item)
		{
			IFieldSet authorFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfileOrcidPublication.Authors)));

			UserProfileOrcidPublication m = new UserProfileOrcidPublication();
			if (fields.HasField(nameof(UserProfileOrcidPublication.Title))) m.Title = item.Title;
			if (fields.HasField(nameof(UserProfileOrcidPublication.Doi))) m.Doi = item.Doi;
			if (fields.HasField(nameof(UserProfileOrcidPublication.Journal))) m.Journal = item.Journal;
			if (fields.HasField(nameof(UserProfileOrcidPublication.Year))) m.Year = item.Year;
			if (!authorFields.IsEmpty() && item.Authors != null)
				m.Authors = item.Authors.Select(x => this.BuildAuthor(authorFields, x)).ToList();
			return m;
		}

		private UserProfileOrcidPublicationAuthor BuildAuthor(IFieldSet fields, Service.UserProfiler.Model.UserProfileResponse.Author item)
		{
			UserProfileOrcidPublicationAuthor m = new UserProfileOrcidPublicationAuthor();
			if (fields.HasField(nameof(UserProfileOrcidPublicationAuthor.FullName))) m.FullName = item.FullName;
			return m;
		}
	}
}
