using Cite.Tools.FieldSet;
using DataGEMS.Gateway.App.Model;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery
{
	public interface ICrossDatasetDiscoveryService
	{
		Task<List<App.Model.CrossDatasetDiscovery>> DiscoverAsync(DiscoverInfo request, IFieldSet fieldSet);
		Task<Model.CorpusAnalysisResponse> CorpusAnalysisAsync(LanguagePilotRequest languagePilotRequest);
		/// <summary>
		/// Checks the indexing status of the given datasets in the Cross Dataset Discovery service.
		/// Returns one entry per distinct requested dataset; datasets not present in the index are reported with status not_indexed.
		/// </summary>
		Task<List<Model.DatasetStatus>> IsInCrossDatasetDiscovery(List<Guid> datasetIds);
	}

	public class DiscoverInfo
	{
		//GOTCHA: Any changes to this model should cause the version to change
		public static String ModelVersion = "V1";
		public String Query { get; set; }
		public int? ResultCount { get; set; }
		public List<Guid> DatasetIds { get; set; }
		public List<Guid> CollectionIds { get; set; }
	}
}
