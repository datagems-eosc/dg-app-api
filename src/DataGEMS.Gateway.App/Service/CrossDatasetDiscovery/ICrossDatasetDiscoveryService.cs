using DataGEMS.Gateway.App.Service.CrossDatasetDiscovery.Model;

namespace DataGEMS.Gateway.App.Service.CrossDatasetDiscovery
{
	public interface ICrossDatasetDiscoveryService
	{
		/// <summary>
		/// Checks the indexing status of the given datasets in the Cross Dataset Discovery service.
		/// Returns one entry per distinct requested dataset; datasets not present in the index are reported with status not_indexed.
		/// </summary>
		Task<List<DatasetStatus>> IsInCrossDatasetDiscovery(List<Guid> datasetIds);
	}
}
