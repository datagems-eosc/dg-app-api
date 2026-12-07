using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.Authorization;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Model.Builder
{
	public class UserProfileKeywordsBuilder : Builder<UserProfileKeywords, Service.UserProfiler.Model.UserProfileKeywordsResponse>
	{
		private readonly QueryFactory _queryFactory;
		private readonly BuilderFactory _builderFactory;

		private AuthorizationFlags _authorize { get; set; } = AuthorizationFlags.None;

		public UserProfileKeywordsBuilder(
			QueryFactory queryFactory,
			BuilderFactory builderFactory,
			ILogger<UserProfileKeywordsBuilder> logger) : base(logger)
		{
			this._queryFactory = queryFactory;
			this._builderFactory = builderFactory;
		}

		public UserProfileKeywordsBuilder Authorize(AuthorizationFlags flags) { this._authorize = flags; return this; }

		public override Task<List<UserProfileKeywords>> Build(IFieldSet fields, IEnumerable<Service.UserProfiler.Model.UserProfileKeywordsResponse> datas)
		{
			this._logger.Debug(new MapLogEntry("building").And("type", nameof(Service.UserProfiler.Model.UserProfileKeywordsResponse)).And("fields", fields).And("dataCount", datas?.Count()));
			if (fields == null || fields.IsEmpty()) return Task.FromResult(Enumerable.Empty<UserProfileKeywords>().ToList());

			IFieldSet keywordFields = fields.ExtractPrefixed(this.AsPrefix(nameof(UserProfileKeywords.Keywords)));

			List<UserProfileKeywords> models = new List<UserProfileKeywords>();
			foreach (Service.UserProfiler.Model.UserProfileKeywordsResponse d in datas ?? new List<Service.UserProfiler.Model.UserProfileKeywordsResponse>())
			{
				UserProfileKeywords m = new UserProfileKeywords();

				if (fields.HasField(nameof(UserProfileKeywords.Status))) m.Status = d.Status;
				if (!keywordFields.IsEmpty() && d.Keywords != null) m.Keywords = d.Keywords.Select(x => this.BuildKeyword(keywordFields, x)).ToList();

				models.Add(m);
			}
			return Task.FromResult(models);
		}

		private UserProfileKeyword BuildKeyword(IFieldSet fields, Service.UserProfiler.Model.UserProfileKeywordsResponse.Keyword item)
		{
			UserProfileKeyword m = new UserProfileKeyword();
			if (fields.HasField(nameof(UserProfileKeyword.Value))) m.Value = item.Value;
			if (fields.HasField(nameof(UserProfileKeyword.Weight))) m.Weight = item.Weight;
			if (fields.HasField(nameof(UserProfileKeyword.Source))) m.Source = item.Source;
			if (fields.HasField(nameof(UserProfileKeyword.LastSeenAt))) m.LastSeenAt = item.LastSeenAt;
			if (fields.HasField(nameof(UserProfileKeyword.Expired))) m.Expired = item.Expired;
			return m;
		}
	}
}
