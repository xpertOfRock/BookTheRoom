using RabbitMQ.Client;

namespace Shared.Messaging.RabbitMq
{
    /// <summary>A queue of one consumer together with its retry and dead-letter queues.</summary>
    public sealed record QueueDefinition(string Name, params string[] EventTypes)
    {
        public string RetryName => Name + ".retry";
        public string DeadName => Name + ".dead";
    }

    /// <summary>
    /// events exchange -> queues. A rejected message waits in the retry queue and comes back;
    /// after MaxDeliveries it stays in the dead-letter queue for a human to look at.
    /// </summary>
    public static class RabbitMqTopology
    {
        public const string EventsExchange = "booktheroom.events";

        /// <summary>BookTheRoom: e-mails to guests.</summary>
        public static readonly QueueDefinition Notifications = new("booktheroom.notifications",
            EventTypes.OrderConfirmed, EventTypes.OrderClosed);

        /// <summary>BookTheRoom: requests and reports of the partners.</summary>
        public static readonly QueueDefinition ChannelRequests = new("booktheroom.channel-requests",
            EventTypes.ChannelReservationRequested, EventTypes.ChannelReservationCancelled, EventTypes.ChannelSyncRequested,
            EventTypes.PartnerStateReported);

        /// <summary>A partner: occupancy of the rooms and answers to its reservations. Every partner gets a copy of each event.</summary>
        public static QueueDefinition Partner(string name) => new(name + ".inbound",
            EventTypes.OrderReserved, EventTypes.OrderConfirmed, EventTypes.OrderCompleted, EventTypes.OrderClosed,
            EventTypes.InventorySnapshot, EventTypes.ChannelReservationRejected,
            EventTypes.ChannelReservationResendRequested, EventTypes.PartnerAuditRequested);

        public static ConnectionFactory CreateFactory(RabbitMqSettings settings) => new()
        {
            HostName = settings.Host,
            Port = settings.Port,
            UserName = settings.UserName,
            Password = settings.Password,
            // The publisher and the consumers reconnect themselves, so that there is only one recovery mechanism.
            AutomaticRecoveryEnabled = false
        };

        /// <summary>
        /// Idempotent. The queues of the receivers are declared before the first message: an event published while
        /// the queue of a service that has never started doesn't exist yet would be dropped by the exchange.
        /// </summary>
        public static async Task DeclareAsync(IChannel channel, RabbitMqSettings settings, CancellationToken token, QueueDefinition? own = null)
        {
            await channel.ExchangeDeclareAsync(EventsExchange, ExchangeType.Topic, durable: true, autoDelete: false, cancellationToken: token);

            var queues = settings.Partners.Select(Partner).Append(Notifications).Append(ChannelRequests);
            if (own is not null) queues = queues.Append(own);

            foreach (var queue in queues.DistinctBy(q => q.Name))
            {
                await DeclareQueue(channel, queue.DeadName, null, token);

                await DeclareQueue(channel, queue.RetryName, new Dictionary<string, object?>
                {
                    ["x-message-ttl"] = settings.RetryDelayMilliseconds,
                    ["x-dead-letter-exchange"] = string.Empty,
                    ["x-dead-letter-routing-key"] = queue.Name
                }, token);

                await DeclareQueue(channel, queue.Name, new Dictionary<string, object?>
                {
                    ["x-dead-letter-exchange"] = string.Empty,
                    ["x-dead-letter-routing-key"] = queue.RetryName
                }, token);

                foreach (var type in queue.EventTypes)
                    await channel.QueueBindAsync(queue.Name, EventsExchange, type, cancellationToken: token);
            }
        }

        private static Task DeclareQueue(IChannel channel, string name, Dictionary<string, object?>? arguments, CancellationToken token) =>
            channel.QueueDeclareAsync(name, durable: true, exclusive: false, autoDelete: false, arguments: arguments, cancellationToken: token);
    }
}
