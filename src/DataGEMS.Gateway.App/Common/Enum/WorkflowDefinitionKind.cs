
using System.ComponentModel;

namespace DataGEMS.Gateway.App.Common
{
	public enum WorkflowDefinitionKind : short
	{
		[Description("Dataset Onboarding")]
		DatasetOnboarding = 0,
		[Description("Dataset Profiling")]
		DatasetProfiling = 1,
		[Description("Dataset Linking Report")]
		DatasetLinkingReport = 2,
		[Description("Dataset Packaging")]
		DatasetPackaging = 3,
		[Description("Dataset Recommendation Registering")]
		DatasetRecommendationRegistering = 4,
		[Description("Dataset CDD Ingest")]
		CDD_Ingest = 5,
		[Description("Dataset DMM Metadata Update")]
		DatasetDmmMetadataUpdate = 6,
		[Description("Dataset CDD Metadata Update")]
		DatasetCddMetadataUpdate = 7,
		[Description("Dataset Packaging Metadata Update")]
		DatasetPackagingMetadataUpdate = 8,
		[Description("Dataset Recommender Metadata Update")]
		DatasetRecommenderMetadataUpdate = 9,
		[Description("Dataset Linking Metadata Update")]
		DatasetLinkingMetadataUpdate = 10,
	}
}
