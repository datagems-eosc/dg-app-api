namespace DataGEMS.Gateway.App.Model
{
	public class Orcid
	{
		public String Id { get; set; }
		public String Name { get; set; }
		public List<OrcidKeyword> Keywords { get; set; }
		public List<OrcidPublication> Publications { get; set; }
	}

	public class OrcidKeyword
	{
		public String Value { get; set; }
		public DateTime? AddedAt { get; set; }
		public DateTime? LastSeenAt { get; set; }
	}

	public class OrcidPublication
	{
		public String Title { get; set; }
		public String Doi { get; set; }
		public String Journal { get; set; }
		public int? Year { get; set; }
		public List<OrcidPublicationAuthor> Authors { get; set; }
	}

	public class OrcidPublicationAuthor
	{
		public String FullName { get; set; }
	}
}
