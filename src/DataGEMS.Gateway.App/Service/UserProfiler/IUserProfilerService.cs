namespace DataGEMS.Gateway.App.Service.UserProfiler
{
	public interface IUserProfilerService
	{
		Task BootstrapAsync();
		Task<App.Model.UserProfile> GetMeAsync(Cite.Tools.FieldSet.IFieldSet fieldSet);
	}
}
