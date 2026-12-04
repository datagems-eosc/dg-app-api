using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.UserProfiler.Model
{
	public class UserProfileRequest
	{
		[JsonProperty("dateOfBirth")]
		public DateTime? DateOfBirth { get; set; }

		[JsonProperty("affiliation")]
		public String Affiliation { get; set; }

		[JsonProperty("location")]
		public LocationInfo Location { get; set; }

		public class LocationInfo
		{
			[JsonProperty("city")]
			public String City { get; set; }

			[JsonProperty("country")]
			public String Country { get; set; }
		}
	}
}
