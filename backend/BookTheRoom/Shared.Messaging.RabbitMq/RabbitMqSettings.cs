namespace Shared.Messaging.RabbitMq
{
    /// <summary>"RabbitMq" configuration section. The password comes from the environment.</summary>
    public class RabbitMqSettings
    {
        public string Host { get; set; } = "localhost";
        public int Port { get; set; } = 5672;
        public string UserName { get; set; } = "guest";
        public string Password { get; set; } = "guest";

        /// <summary>
        /// Partners that sell the rooms. Needed by the service that publishes events for them (BookTheRoom):
        /// it creates their queues, so a partner that is switched off misses nothing.
        /// </summary>
        public string[] Partners { get; set; } = [];

        /// <summary>Pause before a failed message is delivered again. Changing it requires deleting the retry queue.</summary>
        public int RetryDelayMilliseconds { get; set; } = 30_000;

        /// <summary>Deliveries (including the first one) before the message goes to the dead-letter queue.</summary>
        public int MaxDeliveries { get; set; } = 5;

        /// <summary>How often the outbox is checked for unpublished events.</summary>
        public int OutboxPollMilliseconds { get; set; } = 1000;
    }
}
