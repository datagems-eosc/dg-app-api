using Cite.Tools.FieldSet;
using DataGEMS.Gateway.App.Model;
using DataGEMS.Gateway.App.Service.Discovery.Model;

namespace DataGEMS.Gateway.App.Service.Discovery
{
	public interface ICrossDatasetDiscoveryService
	{
		Task<List<App.Model.CrossDatasetDiscovery>> DiscoverAsync(DiscoverInfo request, IFieldSet fieldSet);
		Task<CorpusAnalysisResponse> CorpusAnalysisAsync(LanguagePilotRequest languagePilotRequest);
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
