using Cite.Tools.FieldSet;
using DataGEMS.Gateway.App.Common;
using DataGEMS.Gateway.App.Model;

namespace DataGEMS.Gateway.App.Service.APGenerator
{
	public interface IAPGeneratorService
	{
		Task<AnalyticalPattern> DocumentKeywordSearchAsync(GenericDocumentKeywordSearch search, IFieldSet fields = null);
	}
}