
namespace Shared.Messaging
{
    /// <summary>
    /// Consumer of integration events. Delivery is at-least-once; duplicates are filtered by the inbox.
    /// Throwing means "not processed": the message is retried and finally moved to the dead-letter queue.
    /// </summary>
    public interface IMessageHandler
    {
        Task HandleAsync(MessageEnvelope message, CancellationToken token = default);
    }
}
