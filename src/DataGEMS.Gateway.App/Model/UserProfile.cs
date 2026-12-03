namespace DataGEMS.Gateway.App.Model
{
	public class UserProfile
	{
		public String UserId { get; set; }
		public String Name { get; set; }
		public String Surname { get; set; }
		public DateTime? DateOfBirth { get; set; }
		public String Email { get; set; }
		public String Affiliation { get; set; }
		public UserProfileLocation Location { get; set; }
		public UserProfileOrcid Orcid { get; set; }
	}

	public class UserProfileLocation
	{
		public String City { get; set; }
		public String Country { get; set; }
	}

	public class UserProfileOrcid
	{
		public String Id { get; set; }
		public List<UserProfileOrcidKeyword> Keywords { get; set; }
		public List<UserProfileOrcidPublication> Publications { get; set; }
	}

	public class UserProfileOrcidKeyword
	{
		public String Value { get; set; }
		public DateTime? AddedAt { get; set; }
		public DateTime? LastSeenAt { get; set; }
	}

	public class UserProfileOrcidPublication
	{
		public String Title { get; set; }
		public String Doi { get; set; }
		public String Journal { get; set; }
		public int? Year { get; set; }
		public List<UserProfileOrcidPublicationAuthor> Authors { get; set; }
	}

	public class UserProfileOrcidPublicationAuthor
	{
		public String FullName { get; set; }
	}
}
