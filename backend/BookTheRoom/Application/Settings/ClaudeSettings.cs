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
    }
}
