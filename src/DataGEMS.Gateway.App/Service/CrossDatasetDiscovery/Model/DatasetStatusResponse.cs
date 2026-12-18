using DataGEMS.Gateway.App.Common;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery.Model
{
	public class DatasetStatusResponse
	{
		[JsonProperty("datasets")]
		public List<DatasetStatus> Datasets { get; set; }
	}

	public class DatasetStatus
	{
		[JsonProperty("dataset_id")]
		public Guid DatasetId { get; set; }

		[JsonProperty("available")]
		public Boolean Available { get; set; }

		[JsonProperty("status")]
		[JsonConverter(
		typeof(StringEnumConverter),
		typeof(SnakeCaseNamingStrategy))]
		public DatasetIndexStatus Status { get; set; }

		[JsonProperty("points_indexed")]
		public long PointsIndexed { get; set; }
	}
}
