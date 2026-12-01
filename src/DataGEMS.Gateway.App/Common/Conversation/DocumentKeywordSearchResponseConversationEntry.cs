namespace DataGEMS.Gateway.App.Common.Conversation
{
	public class DocumentKeywordSearchResponseConversationEntry : ConversationEntry
	{
		public override ConversationMessageKind Kind { get { return ConversationMessageKind.DocumentKeywordSearchResponse; } }
		public Model.DocumentKeywordSearchResult Payload { get; set; }
	}
}
