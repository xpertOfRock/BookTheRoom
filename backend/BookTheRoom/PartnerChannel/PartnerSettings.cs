namespace PartnerChannel
{
    /// <summary>
    /// "Partner" configuration section: which partner this instance is. Several partners run the same code,
    /// each with its own name, database and queue.
    /// </summary>
    public class PartnerSettings
    {
        /// <summary>Also the prefix of its queue, so it must be listed in RabbitMq:Partners of BookTheRoom.</summary>
        public string Name { get; set; } = "partner1";
        public string Title { get; set; } = "Partner 1";
        public string Color { get; set; } = "#0f766e";
    }
}
