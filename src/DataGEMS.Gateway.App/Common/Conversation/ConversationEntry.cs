
using Cite.Tools.Json.Inflater;
using Newtonsoft.Json;

namespace DataGEMS.Gateway.App.Common.Conversation
{
	[JsonConverter(typeof(SubTypeConverter))]
	[SubTypeConverterAnchor(nameof(ConversationEntry.Kind), typeof(ConversationMessageKind))]
	[SubTypeConverterMap(ConversationMessageKind.CrossDatasetQuery, typeof(CrossDatasetQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.CrossDatasetResponse, typeof(CrossDatasetResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.InDataExploreQuery, typeof(InDataExploreQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.InDataExploreResponse, typeof(InDataSimpleExploreResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.MatheRecommendationQuery, typeof(MatheRecommendationQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.MatheRecommendationResponse, typeof(MatheRecommendationResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.LinguisticFeaturesQuery, typeof(LinguisticFeaturesQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.LinguisticFeaturesResponse, typeof(LinguisticFeaturesResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.QueryRecommenderQuery, typeof(QueryRecommenderQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.QueryRecommenderResponse, typeof(QueryRecommenderResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.QueryDisambiguationQuery, typeof(QueryDisambiguationQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.QueryDisambiguationResponse, typeof(QueryDisambiguationResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.IntentDisambiguation, typeof(IntentDisambiguationConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.IntentDisambiguationResponse, typeof(IntentDisambiguationResponseConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.DocumentKeywordSearchQuery, typeof(DocumentKeywordSearchQueryConversationEntry))]
	[SubTypeConverterMap(ConversationMessageKind.DocumentKeywordSearchResponse, typeof(DocumentKeywordSearchResponseConversationEntry))]
	public abstract class ConversationEntry
	{
		public abstract ConversationMessageKind Kind { get; }
		public String KindName => Kind.ToString(); //No builder maps Kind
		public String Version { get; set; }
		[JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
		public String TrackAs { get; set; }
	}
}
