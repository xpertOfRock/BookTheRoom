using System.Text.Json;

namespace Application.Ai
{
    public static class AiPurposes
    {
        public const string Chat = "chat";
        // Checks that a guest's question is about trips and the site before the chat model sees it.
        public const string ChatGuard = "chat-guard";
        public const string Discrepancy = "discrepancy";

        /// <summary>Paid from the guests' part of the budget and answered by the cheaper chat model.</summary>
        public static readonly string[] Guest = [Chat, ChatGuard];
    }

    public enum AiEffort { Low, Medium, High }

    public sealed record AiMessage(bool IsUser, string Text);

    /// <summary>A function the model may call. Execute gets the arguments chosen by the model: validate them.</summary>
    public sealed record AiTool(string Name, string Description, JsonElement Properties, string[] Required, Func<JsonElement, CancellationToken, Task<string>> Execute);

    /// <param name="System">Must not change between requests, otherwise it is not cached.</param>
    /// <param name="OutputSchema">JSON schema of the answer; null for plain text.</param>
    public sealed record AiRequest(
        string Purpose,
        string System,
        IReadOnlyList<AiMessage> Messages,
        AiEffort Effort,
        IReadOnlyList<AiTool>? Tools = null,
        JsonElement? OutputSchema = null);

    public sealed record AiAnswer(string Text, string Model, decimal CostUsd);

    /// <summary>The language model. Everything that depends on its provider is behind this interface.</summary>
    public interface IAiClient
    {
        bool IsConfigured { get; }

        /// <summary>Throws AiUnavailableException if there is no answer for any reason, including a spent budget.</summary>
        Task<AiAnswer> AskAsync(AiRequest request, CancellationToken token = default);
    }

    public interface IAiUsageStore
    {
        /// <param name="purpose">Null for all purposes together.</param>
        Task<decimal> GetCostTodayAsync(string? purpose = null, CancellationToken token = default);
        Task AddAsync(AiUsage usage, CancellationToken token = default);
    }
}
