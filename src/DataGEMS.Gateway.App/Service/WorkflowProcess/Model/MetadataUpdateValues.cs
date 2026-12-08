using DataGEMS.Gateway.App.Model;

namespace DataGEMS.Gateway.App.Service.WorkflowProcess.Model
{
	/// <summary>
	/// The top-level metadata of a dataset as it will be after a metadata update, and the logic to find which fields changed.
	/// Field names are the DAG parameter names, the same as the ones of the DATASET_PROFILING DAG.
	/// </summary>
	public class MetadataUpdateValues
	{
		public const String FieldName = "name";
		public const String FieldDescription = "description";
		public const String FieldHeadline = "headline";
		public const String FieldFieldOfScience = "fields_of_science";
		public const String FieldLanguage = "languages";
		public const String FieldKeywords = "keywords";
		public const String FieldCountry = "countries";
		public const String FieldUrl = "url";
		public const String FieldDoi = "doi";
		public const String FieldDatePublished = "date_published";
		public const String FieldCiteAs = "citeAs";
		public const String FieldLicense = "license";

		public static readonly IReadOnlyList<String> AllFields = [
			FieldName, FieldDescription, FieldHeadline, FieldFieldOfScience, FieldLanguage, FieldKeywords,
			FieldCountry, FieldUrl, FieldDoi, FieldDatePublished, FieldCiteAs, FieldLicense,
		];

		public Guid Id { get; set; }
		public String Name { get; set; }
		public String Description { get; set; }
		public String Headline { get; set; }
		public List<String> FieldOfScience { get; set; }
		public List<String> Language { get; set; }
		public List<String> Keywords { get; set; }
		public List<String> Country { get; set; }
		public String Url { get; set; }
		public String Doi { get; set; }
		public DateOnly? DatePublished { get; set; }
		public String CiteAs { get; set; }
		public String License { get; set; }

		/// <summary>
		/// Takes each field from the request, or from the current dataset when the request leaves it empty.
		/// Clearing a field is not supported: the AP sent to MoMa drops empty values and MoMa merges properties,
		/// so an empty value in the request means "keep the current one".
		/// </summary>
		public static MetadataUpdateValues Merge(DatasetPersist requested, Dataset current)
		{
			return new MetadataUpdateValues
			{
				Id = requested.Id.Value,
				Name = Pick(requested.Name, current.Name),
				Description = Pick(requested.Description, current.Description),
				Headline = Pick(requested.Headline, current.Headline),
				FieldOfScience = Pick(requested.FieldOfScience, current.FieldOfScience),
				Language = Pick(requested.Language, current.Language),
				Keywords = Pick(requested.Keywords, current.Keywords),
				Country = Pick(requested.Country, current.Country),
				Url = Pick(requested.Url, current.Url),
				Doi = Pick(requested.Doi, current.Doi),
				DatePublished = requested.DatePublished ?? current.DatePublished,
				CiteAs = Pick(requested.CiteAs, current.CiteAs),
				License = Pick(requested.License, current.License),
			};
		}

		public static MetadataUpdateValues FromDataset(Dataset current)
		{
			return new MetadataUpdateValues
			{
				Id = current.Id.Value,
				Name = current.Name,
				Description = current.Description,
				Headline = current.Headline,
				FieldOfScience = current.FieldOfScience,
				Language = current.Language,
				Keywords = current.Keywords,
				Country = current.Country,
				Url = current.Url,
				Doi = current.Doi,
				DatePublished = current.DatePublished,
				CiteAs = current.CiteAs,
				License = current.License,
			};
		}

		public List<String> ChangedFields(Dataset current)
		{
			List<String> changed = [];
			if (!SameText(this.Name, current.Name)) changed.Add(FieldName);
			if (!SameText(this.Description, current.Description)) changed.Add(FieldDescription);
			if (!SameText(this.Headline, current.Headline)) changed.Add(FieldHeadline);
			if (!SameList(this.FieldOfScience, current.FieldOfScience)) changed.Add(FieldFieldOfScience);
			if (!SameList(this.Language, current.Language)) changed.Add(FieldLanguage);
			if (!SameList(this.Keywords, current.Keywords)) changed.Add(FieldKeywords);
			if (!SameList(this.Country, current.Country)) changed.Add(FieldCountry);
			if (!SameText(this.Url, current.Url)) changed.Add(FieldUrl);
			if (!SameText(this.Doi, current.Doi)) changed.Add(FieldDoi);
			if (this.DatePublished != current.DatePublished) changed.Add(FieldDatePublished);
			if (!SameText(this.CiteAs, current.CiteAs)) changed.Add(FieldCiteAs);
			if (!SameText(this.License, current.License)) changed.Add(FieldLicense);
			return changed;
		}

		private static String Pick(String requested, String current) => String.IsNullOrWhiteSpace(requested) ? current : requested;
		private static List<String> Pick(List<String> requested, List<String> current) => requested == null || requested.Count == 0 ? current : requested;

		private static Boolean SameText(String a, String b) => String.Equals(a ?? String.Empty, b ?? String.Empty, StringComparison.Ordinal);

		private static Boolean SameList(List<String> a, List<String> b)
		{
			IEnumerable<String> left = a ?? Enumerable.Empty<String>();
			IEnumerable<String> right = b ?? Enumerable.Empty<String>();
			return left.SequenceEqual(right, StringComparer.Ordinal);
		}
	}
}
