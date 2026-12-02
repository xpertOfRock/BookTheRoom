using Application.Messaging;
using Shared.Messaging.RabbitMq;

namespace Infrastructure.Data.Repositories
{
    public class OutboxRepository(ApplicationDbContext context) : IOutboxRepository
    {
        public void Add(OrderEvent orderEvent) => Add(OrderEventTypes.For(orderEvent.Status), orderEvent);

        public void Add(string eventType, object payload) => context.AddToOutbox(eventType, payload);
    }
}
