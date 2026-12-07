namespace DataGEMS.Gateway.App.Service.UserProfiler
{
	public interface IUserProfilerService
	{
		Task BootstrapAsync();
		Task<App.Model.UserProfile> GetMeAsync(Cite.Tools.FieldSet.IFieldSet fieldSet);
		Task<App.Model.UserProfile> UpdateMeAsync(App.Model.UserProfilePersist model, Cite.Tools.FieldSet.IFieldSet fieldSet);
		Task<App.Model.Orcid> GetOrcidSummaryAsync(String orcidId, Cite.Tools.FieldSet.IFieldSet fieldSet);
		Task<App.Model.UserProfile> LinkOrcidAsync(App.Model.UserProfileOrcidPersist model, Cite.Tools.FieldSet.IFieldSet fieldSet);
		Task UnlinkOrcidAsync();
		Task<App.Model.UserProfileKeywords> GetMyKeywordsAsync(Cite.Tools.FieldSet.IFieldSet fieldSet);
	}
}
