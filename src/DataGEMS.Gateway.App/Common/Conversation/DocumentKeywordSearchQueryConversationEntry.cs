namespace DataGEMS.Gateway.App.Common.Conversation
{
	public class DocumentKeywordSearchQueryConversationEntry : ConversationEntry
	{
		public override ConversationMessageKind Kind { get { return ConversationMessageKind.DocumentKeywordSearchQuery; } }
		public Model.GenericDocumentKeywordSearch Payload { get; set; }
	}
}
