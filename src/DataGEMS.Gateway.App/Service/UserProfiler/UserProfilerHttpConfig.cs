namespace DataGEMS.Gateway.App.Service.UserProfiler;

public class UserProfilerHttpConfig
{
	public String Scope { get; set; }
	public String BaseUrl { get; set; }
	public String BootstrapEndpoint { get; set; }
	public String MeEndpoint { get; set; }
	public String UpdateMeEndpoint { get; set; }
	public String OrcidSummaryEndpoint { get; set; }
	public String LinkOrcidEndpoint { get; set; }
	public String UnlinkOrcidEndpoint { get; set; }
	public String KeywordsEndpoint { get; set; }
}
