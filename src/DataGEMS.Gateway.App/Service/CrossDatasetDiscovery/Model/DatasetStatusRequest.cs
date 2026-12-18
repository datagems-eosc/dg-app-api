using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery.Model
{
	public class DatasetStatusRequest
	{
		[JsonProperty("dataset_ids")]
		public List<Guid> DatasetIds { get; set; }
	}
}
