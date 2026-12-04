using Cite.Tools.Data.Builder;
using Cite.Tools.Data.Query;
using Cite.Tools.FieldSet;
using Cite.Tools.Logging;
using Cite.Tools.Logging.Extensions;
using DataGEMS.Gateway.App.Authorization;
using Microsoft.Extensions.Logging;

namespace DataGEMS.Gateway.App.Model.Builder
{
	public class OrcidBuilder : Builder<Orcid, Service.UserProfiler.Model.OrcidResponse>
	{
		private readonly QueryFactory _queryFactory;
		private readonly BuilderFactory _builderFactory;

		private AuthorizationFlags _authorize { get; set; } = AuthorizationFlags.None;

		public OrcidBuilder(
			QueryFactory queryFactory,
			BuilderFactory builderFactory,
			ILogger<OrcidBuilder> logger) : base(logger)
		{
			this._queryFactory = queryFactory;
			this._builderFactory = builderFactory;
		}

		public OrcidBuilder Authorize(AuthorizationFlags flags) { this._authorize = flags; return this; }

		public override Task<List<Orcid>> Build(IFieldSet fields, IEnumerable<Service.UserProfiler.Model.OrcidResponse> datas)
		{
			this._logger.Debug(new MapLogEntry("building").And("type", nameof(Service.UserProfiler.Model.OrcidResponse)).And("fields", fields).And("dataCount", datas?.Count()));
			if (fields == null || fields.IsEmpty()) return Task.FromResult(Enumerable.Empty<Orcid>().ToList());

			IFieldSet keywordFields = fields.ExtractPrefixed(this.AsPrefix(nameof(Orcid.Keywords)));
			IFieldSet publicationFields = fields.ExtractPrefixed(this.AsPrefix(nameof(Orcid.Publications)));

			List<Orcid> models = new List<Orcid>();
			foreach (Service.UserProfiler.Model.OrcidResponse d in datas ?? new List<Service.UserProfiler.Model.OrcidResponse>())
			{
				Orcid m = new Orcid();

				if (fields.HasField(nameof(Orcid.Id))) m.Id = d.Id;
				if (fields.HasField(nameof(Orcid.Name))) m.Name = d.Name;
				if (!keywordFields.IsEmpty() && d.Keywords != null) m.Keywords = d.Keywords.Select(x => this.BuildKeyword(keywordFields, x)).ToList();
				if (!publicationFields.IsEmpty() && d.Publications != null) m.Publications = d.Publications.Select(x => this.BuildPublication(publicationFields, x)).ToList();

				models.Add(m);
			}
			return Task.FromResult(models);
		}

		private OrcidKeyword BuildKeyword(IFieldSet fields, Service.UserProfiler.Model.OrcidResponse.Keyword item)
		{
			OrcidKeyword m = new OrcidKeyword();
			if (fields.HasField(nameof(OrcidKeyword.Value))) m.Value = item.Value;
			if (fields.HasField(nameof(OrcidKeyword.AddedAt))) m.AddedAt = item.AddedAt;
			if (fields.HasField(nameof(OrcidKeyword.LastSeenAt))) m.LastSeenAt = item.LastSeenAt;
			return m;
		}

		private OrcidPublication BuildPublication(IFieldSet fields, Service.UserProfiler.Model.OrcidResponse.Publication item)
		{
			IFieldSet authorFields = fields.ExtractPrefixed(this.AsPrefix(nameof(OrcidPublication.Authors)));

			OrcidPublication m = new OrcidPublication();
			if (fields.HasField(nameof(OrcidPublication.Title))) m.Title = item.Title;
			if (fields.HasField(nameof(OrcidPublication.Doi))) m.Doi = item.Doi;
			if (fields.HasField(nameof(OrcidPublication.Journal))) m.Journal = item.Journal;
			if (fields.HasField(nameof(OrcidPublication.Year))) m.Year = item.Year;
			if (!authorFields.IsEmpty() && item.Authors != null)
				m.Authors = item.Authors.Select(x => this.BuildAuthor(authorFields, x)).ToList();
			return m;
		}

		private OrcidPublicationAuthor BuildAuthor(IFieldSet fields, Service.UserProfiler.Model.OrcidResponse.Author item)
		{
			OrcidPublicationAuthor m = new OrcidPublicationAuthor();
			if (fields.HasField(nameof(OrcidPublicationAuthor.FullName))) m.FullName = item.FullName;
			return m;
		}
	}
}
