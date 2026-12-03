using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.UserProfiler.Model
{
	public class UserProfileResponse
	{
		[JsonProperty("userId")]
		public string UserId { get; set; }

		[JsonProperty("name")]
		public string Name { get; set; }

		[JsonProperty("surname")]
		public string Surname { get; set; }

		[JsonProperty("dateOfBirth")]
		public DateTime? DateOfBirth { get; set; }

		[JsonProperty("email")]
		public string Email { get; set; }

		[JsonProperty("affiliation")]
		public string Affiliation { get; set; }

		[JsonProperty("location")]
		public LocationInfo Location { get; set; }

		[JsonProperty("orcid")]
		public OrcidInfo Orcid { get; set; }

		public class LocationInfo
		{
			[JsonProperty("city")]
			public string City { get; set; }

			[JsonProperty("country")]
			public string Country { get; set; }
		}

		public class OrcidInfo
		{
			[JsonProperty("id")]
			public string Id { get; set; }

			[JsonProperty("keywords")]
			public List<Keyword> Keywords { get; set; }

			[JsonProperty("publications")]
			public List<Publication> Publications { get; set; }
		}

		public class Keyword
		{
			[JsonProperty("value")]
			public string Value { get; set; }

			[JsonProperty("addedAt")]
			public DateTime? AddedAt { get; set; }

			[JsonProperty("lastSeenAt")]
			public DateTime? LastSeenAt { get; set; }
		}

		public class Publication
		{
			[JsonProperty("title")]
			public string Title { get; set; }

			[JsonProperty("doi")]
			public string Doi { get; set; }

			[JsonProperty("journal")]
			public string Journal { get; set; }

			[JsonProperty("year")]
			public int? Year { get; set; }

			[JsonProperty("authors")]
			public List<Author> Authors { get; set; }
		}

		public class Author
		{
			[JsonProperty("fullName")]
			public string FullName { get; set; }
		}
	}
}
