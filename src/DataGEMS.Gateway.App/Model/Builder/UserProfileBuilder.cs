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

		public override async Task<List<UserProfile>> Build(IFieldSet fields, IEnumerable<Service.UserProfiler.Model.UserProfileResponse> datas)
		{
			this._logger.Debug(new MapLogEntry("building").And("type", nameof(Service.UserProfiler.Model.UserProfileResponse)).And("fields", fields).And("dataCount", datas?.Count()));
			if (fields == null || fields.IsEmpty()) return Enumerable.Empty<UserProfile>().ToList();

			IFieldSet locationFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfile.Location)));
			IFieldSet orcidFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfile.Orcid)));
			Dictionary<String, Orcid> orcidMap = await this.CollectOrcids(orcidFields, datas);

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
				if (!orcidFields.IsEmpty() && orcidMap != null && d.Orcid?.Id != null && orcidMap.ContainsKey(d.Orcid.Id)) m.Orcid = orcidMap[d.Orcid.Id];

				models.Add(m);
			}
			return models;
		}

		private UserProfileLocation BuildLocation(IFieldSet fields, Service.UserProfiler.Model.UserProfileResponse.LocationInfo item)
		{
			UserProfileLocation m = new UserProfileLocation();
			if (fields.HasField(nameof(UserProfileLocation.City))) m.City = item.City;
			if (fields.HasField(nameof(UserProfileLocation.Country))) m.Country = item.Country;
			return m;
		}

		private async Task<Dictionary<String, Orcid>> CollectOrcids(IFieldSet fields, IEnumerable<Service.UserProfiler.Model.UserProfileResponse> datas)
		{
			if (fields.IsEmpty() || !datas.Any()) return null;
			this._logger.Debug(new MapLogEntry("building related").And("type", nameof(App.Model.Orcid)).And("fields", fields).And("dataCount", datas?.Count()));

			List<Service.UserProfiler.Model.OrcidResponse> orcidDatas = datas.Where(x => x.Orcid?.Id != null).Select(x => x.Orcid).DistinctBy(x => x.Id).ToList();

			Dictionary<String, Orcid> itemMap = null;
			if (!fields.HasOtherField(this.AsIndexer(nameof(Orcid.Id)))) itemMap = this.AsEmpty(orcidDatas.Select(x => x.Id), x => new Orcid() { Id = x }, x => x.Id);
			else
			{
				IFieldSet clone = new FieldSet(fields.Fields).Ensure(nameof(Orcid.Id));
				itemMap = await this._builderFactory.Builder<OrcidBuilder>().Authorize(this._authorize).AsForeignKey(orcidDatas, clone, x => x.Id);
			}
			if (!fields.HasField(nameof(Orcid.Id))) itemMap.Values.Where(x => x != null).ToList().ForEach(x => x.Id = null);

			return itemMap;
		}
	}
}
