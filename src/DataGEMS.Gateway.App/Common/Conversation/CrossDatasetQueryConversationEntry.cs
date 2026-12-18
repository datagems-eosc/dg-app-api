
namespace DataGEMS.Gateway.App.Common.Conversation
{
	public class CrossDatasetQueryConversationEntry : ConversationEntry
	{
		public override ConversationMessageKind Kind { get { return ConversationMessageKind.CrossDatasetQuery; } }
		public Service.CrossDatasetDiscovery.DiscoverInfo Payload { get; set; }
	}
}
