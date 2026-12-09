using DataGEMS.Gateway.App.Model;

namespace DataGEMS.Gateway.App.Service.WorkflowProcess.Model
{
	/// <summary>
	/// The top-level metadata of a dataset as it will be after a metadata update.
	/// Every step of the metadata update process gets all of these values, as the DAG parameters of the metadata update DAGs.
	/// </summary>
	public class MetadataUpdateValues
	{
		public Guid Id { get; set; }
		public String Name { get; set; }
		public String Description { get; set; }
		public String Headline { get; set; }
		public List<String> FieldsOfScience { get; set; }
		public List<String> Languages { get; set; }
		public List<String> Keywords { get; set; }
		public List<String> Countries { get; set; }
		public String Url { get; set; }
		public String CiteAs { get; set; }
		public String License { get; set; }

		/// <summary>
		/// Takes each field from the request, or from the current dataset when the request leaves it empty.
		/// The request carries the full metadata, so this only matters for the optional fields (languages, cite as, url).
		/// Clearing a field is not supported: the AP sent to MoMa drops empty values and MoMa merges properties,
		/// so an empty value in the request means "keep the current one".
		/// </summary>
		public static MetadataUpdateValues Merge(DatasetMetadataUpdate requested, Dataset current)
		{
			return new MetadataUpdateValues
			{
				Id = requested.Id.Value,
				Name = Pick(requested.Name, current.Name),
				Description = Pick(requested.Description, current.Description),
				Headline = Pick(requested.Headline, current.Headline),
				FieldsOfScience = Pick(requested.FieldOfScience, current.FieldOfScience),
				Languages = Pick(requested.Language, current.Language),
				Keywords = Pick(requested.Keywords, current.Keywords),
				Countries = Pick(requested.Country, current.Country),
				Url = Pick(requested.Url, current.Url),
				CiteAs = Pick(requested.CiteAs, current.CiteAs),
				License = Pick(requested.License, current.License),
			};
		}

		/// <summary>
		/// The values a finished step reported back in its callback, to pass on to the next step unchanged
		/// </summary>
		public static MetadataUpdateValues FromStepMetadata(Guid datasetId, WorkflowMetadataUpdateStepFinalize.MetadataValues metadata)
		{
			return new MetadataUpdateValues
			{
				Id = datasetId,
				Name = metadata.Name,
				Description = metadata.Description,
				Headline = metadata.Headline,
				FieldsOfScience = metadata.FieldsOfScience,
				Languages = metadata.Languages,
				Keywords = metadata.Keywords,
				Countries = metadata.Countries,
				Url = metadata.Url,
				CiteAs = metadata.CiteAs,
				License = metadata.License,
			};
		}

		private static String Pick(String requested, String current) => String.IsNullOrWhiteSpace(requested) ? current : requested;
		private static List<String> Pick(List<String> requested, List<String> current) => requested == null || requested.Count == 0 ? current : requested;
	}
}
