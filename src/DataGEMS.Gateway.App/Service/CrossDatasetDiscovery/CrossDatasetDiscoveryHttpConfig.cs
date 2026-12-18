namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery
{
	public class CrossDatasetDiscoveryHttpConfig
	{
		public String Scope { get; set; }
		public String BaseUrl { get; set; }
		public String DatasetStatusEndpoint { get; set; }
		public int DatasetStatusMaxBatchSize { get; set; } = 100;
	}
}
