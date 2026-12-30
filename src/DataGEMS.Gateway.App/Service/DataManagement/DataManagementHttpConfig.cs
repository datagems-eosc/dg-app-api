namespace DataGEMS.Gateway.App.Service.DataManagement
{
    public class DataManagementHttpConfig
    {
        public string Scope { get; set; }
        public string BaseUrl { get; set; }
        public string DatasetQueryEndpoint { get; set; }
		public int MaximumDatasetQueryPageSize { get; set; }
		public int DatasetQueryBatchSize { get; set; } = 100;
	}
}

