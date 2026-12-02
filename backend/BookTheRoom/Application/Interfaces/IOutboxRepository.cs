using Application.Messaging;

namespace Application.Interfaces
{
    /// <summary>
    /// Transactional outbox: the event is stored in the same transaction as the change it describes,
    /// so neither can exist without the other. A background service publishes it later.
    /// </summary>
    public interface IOutboxRepository
    {
        void Add(OrderEvent orderEvent);
        void Add(string eventType, object payload);
    }
}
