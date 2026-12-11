namespace Application.Settings
{
    /// <summary>"Claude" configuration section. Only the key is a secret and comes from the environment.</summary>
    public class ClaudeSettings
    {
        public string? ApiKey { get; set; }
        public string Model { get; set; } = "claude-opus-5-5";

        /// <summary>Another model for the chat with guests. Empty: the same one.</summary>
        public string? ChatModel { get; set; }

        /// <summary>Requests are refused when today's (UTC) cost reaches this amount.</summary>
        public decimal DailyBudgetUsd { get; set; } = 0.5m;

        /// <summary>The part of it that guests can spend in the chat, so that the administrator always has the rest.</summary>
        public decimal ChatDailyBudgetUsd { get; set; } = 0.3m;

        /// <summary>
        /// A secret of the site's operator, from the environment like the API key. Sent in the X-Assistant-Key header,
        /// it lifts the chat's limitation to trips and the site; the tools stay read-only. Empty or shorter than 64 characters: switched off.
        /// </summary>
        public string? OperatorKey { get; set; }
    }
}
