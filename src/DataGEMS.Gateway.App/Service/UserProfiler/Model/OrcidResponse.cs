using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Service.UserProfiler.Model
{
	public class OrcidResponse
	{
		[JsonProperty("id")]
		public String Id { get; set; }

		[JsonProperty("name")]
		public String Name { get; set; }

		[JsonProperty("keywords")]
		public List<Keyword> Keywords { get; set; }

		[JsonProperty("publications")]
		public List<Publication> Publications { get; set; }

		public class Keyword
		{
			[JsonProperty("value")]
			public String Value { get; set; }

			[JsonProperty("addedAt")]
			public DateTime? AddedAt { get; set; }

			[JsonProperty("lastSeenAt")]
			public DateTime? LastSeenAt { get; set; }
		}

		public class Publication
		{
			[JsonProperty("title")]
			public String Title { get; set; }

			[JsonProperty("doi")]
			public String Doi { get; set; }

			[JsonProperty("journal")]
			public String Journal { get; set; }

			[JsonProperty("year")]
			public int? Year { get; set; }

			[JsonProperty("authors")]
			public List<Author> Authors { get; set; }
		}

		public class Author
		{
			[JsonProperty("fullName")]
			public String FullName { get; set; }
		}
	}
}
