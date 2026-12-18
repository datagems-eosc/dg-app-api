using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery.Model
{
	public class CrossDatasetDiscoveryRequest
	{
		[JsonProperty("query")]
		public string Query { get; set; }
		[JsonProperty("k")]
		public int ResultCount { get; set; }
		[JsonProperty("dataset_ids")]
		public List<Guid> DatasetIds { get; set; }
	}
}
