namespace DataGEMS.Gateway.App.Model
{
	public class UserProfileKeywords
	{
		public String Status { get; set; }
		public List<UserProfileKeyword> Keywords { get; set; }
	}

	public class UserProfileKeyword
	{
		public String Value { get; set; }
		public Double? Weight { get; set; }
		public String Source { get; set; }
		public DateTime? LastSeenAt { get; set; }
		public Boolean? Expired { get; set; }
	}
}
