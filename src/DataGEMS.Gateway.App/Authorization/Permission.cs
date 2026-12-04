
namespace DataGEMS.Gateway.App.Authorization
{
	public static class Permission
	{
		//Authorization
		public const String LookupContextGrantOther = "LookupContextGrantOther";
		public const String LookupContextGrantGroups = "LookupContextGrantGroups";
		public const String AddUserToContextGrantGroup = "AddUserToContextGrantGroup";
		public const String RemoveUserFromContextGrantGroup = "RemoveUserFromContextGrantGroup";
		public const String LookupDatasetContextGrants = "LookupDatasetContextGrants";
		//Collection
		public const String BrowseCollection = "BrowseCollection";
		public const String CreateCollection = "CreateCollection";
		public const String EditCollection = "EditCollection";
		public const String DeleteCollection = "DeleteCollection";
		//Conversation
		public const String BrowseConversation = "BrowseConversation";
		public const String EditConversation = "EditConversation";
		public const String DeleteConversation = "DeleteConversation";
		//ConversationDataset
		public const String BrowseConversationDataset = "BrowseConversationDataset";
		public const String EditConversationDataset = "EditConversationDataset";
		public const String DeleteConversationDataset = "DeleteConversationDataset";
		//ConversationMessage
		public const String BrowseConversationMessage = "BrowseConversationMessage";
		public const String EditConversationMessage = "EditConversationMessage";
		public const String DeleteConversationMessage = "DeleteConversationMessage";
		//CrossDatasetDiscovery
		public const String CanExecuteCrossDatasetDiscovery = "CanExecuteCrossDatasetDiscovery";
		//InDataExploration
		public const String CanExecuteInDataExploration = "CanExecuteInDataExploration";
		public const String CanDisambiguate = "CanDisambiguate";
		public const String CanPowerDisambiguate = "CanPowerDisambiguate";
		//QueryRecommendation
		public const String CanExecuteQueryRecommendation = "CanExecuteQueryRecommendation";
		//DatasetRecommendation
		public const String CanRetrievePackage = "CanRetrievePackage";
		public const String CanRecommend = "CanRecommend";
		public const string CanRecommendMathE = "CanRecommendMathE";
		//Dataset
		public const String BrowseDataset = "BrowseDataset";
		public const String ProfileDataset = "ProfileDataset";
		public const String PackageDataset = "PackageDataset";
		public const String RecommendationRegisterDataset = "RecommendationRegisterDataset";
		public const String CddIngestDataset = "CddIngestDataset";
		public const String EditDataset = "EditDataset";
		public const String DeleteDataset = "DeleteDataset";
		public const String SearchDataset = "SearchDataset";
		public const String PowerSearchDataset = "PowerSearchDataset";
		public const String DownloadDatasetFile = "DownloadDatasetFile";
		public const String BrowseDatasetFiles = "BrowseDatasetFiles";
		public const String LinkRefineDataset = "LinkRefineDataset";
		public const String UploadDatasetFile = "UploadDatasetFile";
		//DatasetCollection
		public const String BrowseDatasetCollection = "BrowseDatasetCollection";
		//IntentDisambiguation
		public const String CanExecuteIntentDisambiguation = "CanExecuteIntentDisambiguation";
		//Orcid
		public const String BrowseOrcid = "BrowseOrcid";
		//Pilot
		public const String CanExecuteLinguisticFeatures = "CanExecuteLinguisticFeatures";
		//User
		public const String BrowseUser = "BrowseUser";
		public const String BrowseUserGroup = "BrowseUserGroup";
		//Vocabulary
		public const String BrowseFieldsOfScienceVocabulary = "BrowseFieldsOfScienceVocabulary";
		public const String BrowseLicenseVocabulary = "BrowseLicenseVocabulary";
		//Workflow
		public const String BrowseWorkflowDefinition = "BrowseWorkflowDefinition";
		public const String CanExecuteDatasetOnboarding = "CanExecuteDatasetOnboarding";
		public const String CanExecuteDatasetProfiling = "CanExecuteDatasetProfiling";
		public const String CanExecuteDatasetLinkingReport = "CanExecuteDatasetLinkingReport";
		public const String CanExecuteDatasetPackaging = "CanExecuteDatasetPackaging";
		public const String CanExecuteDatasetRecommendationRegistering = "CanExecuteDatasetRecommendationRegistering";
		public const String CanExecuteDatasetCddIngest = "CanExecuteDatasetCddIngest";
		public const String BrowseWorkflowExecution = "BrowseWorkflowExecution";
		public const String BrowseWorkflowTask = "BrowseWorkflowTask";
		public const String BrowseWorkflowTaskInstance = "BrowseWorkflowTaskInstance";
		public const String BrowseWorkflowXCom = "BrowseWorkflowXCom";
		public const String BrowseWorkflowTaskLog = "BrowseWorkflowTaskLog";
		public const String RerunWorkflowTask = "RerunWorkflowTask";
		//Workflow Process
		public const String BrowseWorkflowProcess = "BrowseWorkflowProcess";
		public const String EditWorkflowProcess = "EditWorkflowProcess";
		public const String BrowseWorkflowProcessConfig = "BrowseWorkflowProcessConfig";
		//Workflow Process Step
		public const String BrowseWorkflowProcessStep = "BrowseWorkflowProcessStep";
		public const String EditWorkflowProcessStep = "EditWorkflowProcessStep";
	}
}
