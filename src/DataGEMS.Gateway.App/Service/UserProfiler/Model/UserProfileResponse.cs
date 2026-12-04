using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.UserProfiler.Model
{
	public class UserProfileResponse
	{
		[JsonProperty("userId")]
		public String UserId { get; set; }

		[JsonProperty("name")]
		public String Name { get; set; }

		[JsonProperty("surname")]
		public String Surname { get; set; }

		[JsonProperty("dateOfBirth")]
		public DateTime? DateOfBirth { get; set; }

		[JsonProperty("email")]
		public String Email { get; set; }

		[JsonProperty("affiliation")]
		public String Affiliation { get; set; }

		[JsonProperty("location")]
		public LocationInfo Location { get; set; }

		[JsonProperty("orcid")]
		public OrcidResponse Orcid { get; set; }

		public class LocationInfo
		{
			[JsonProperty("city")]
			public String City { get; set; }

			[JsonProperty("country")]
			public String Country { get; set; }
		}
	}
}
