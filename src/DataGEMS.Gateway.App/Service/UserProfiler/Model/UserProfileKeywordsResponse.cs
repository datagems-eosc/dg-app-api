using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.UserProfiler.Model
{
	public class UserProfileKeywordsResponse
	{
		[JsonProperty("status")]
		public String Status { get; set; }

		[JsonProperty("keywords")]
		public List<Keyword> Keywords { get; set; }

		public class Keyword
		{
			[JsonProperty("value")]
			public String Value { get; set; }

			[JsonProperty("weight")]
			public Double? Weight { get; set; }

			[JsonProperty("source")]
			public String Source { get; set; }

			[JsonProperty("lastSeenAt")]
			public DateTime? LastSeenAt { get; set; }

			[JsonProperty("expired")]
			public Boolean? Expired { get; set; }
		}
	}
}
