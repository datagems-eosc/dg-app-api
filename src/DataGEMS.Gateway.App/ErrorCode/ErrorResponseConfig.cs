
namespace DataGEMS.Gateway.App.ErrorCode
{
	public class ErrorResponseConfig
	{
		public String Source { get; set; }
		public String UpstreamErrorCode { get; set; }
		/// <summary>
		/// Repository name of each underpinning service, keyed by the <see cref="DataGEMS.Gateway.App.Common.UnderpinningServiceType"/> name.
		/// Used as the <c>source</c> of the causes the gateway reports on behalf of services that did not return a valid error object.
		/// </summary>
		public Dictionary<String, String> ServiceSources { get; set; }
	}
}
