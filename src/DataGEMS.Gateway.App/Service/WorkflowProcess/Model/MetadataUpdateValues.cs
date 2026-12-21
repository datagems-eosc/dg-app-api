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
		/// Takes every field from the request as is. The request carries the full metadata,
		/// so the new values always replace the current ones, empty values included.
		/// </summary>
		public static MetadataUpdateValues FromRequest(DatasetMetadataUpdate requested)
		{
			return new MetadataUpdateValues
			{
				Id = requested.Id.Value,
				Name = requested.Name,
				Description = requested.Description,
				Headline = requested.Headline,
				FieldsOfScience = requested.FieldOfScience,
				Languages = requested.Language,
				Keywords = requested.Keywords,
				Countries = requested.Country,
				Url = requested.Url,
				CiteAs = requested.CiteAs,
				License = requested.License,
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
	}
}
