using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.UserProfiler.Model
{
	public class UserProfileOrcidRequest
	{
		[JsonProperty("id")]
		public String Id { get; set; }
	}
}
