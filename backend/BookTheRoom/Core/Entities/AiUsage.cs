namespace Core.Entities
{
    /// <summary>One request to the language model: what it was for and what it cost. No texts are stored.</summary>
    public class AiUsage
    {
        public int Id { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public string Purpose { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public long InputTokens { get; set; }
        public long OutputTokens { get; set; }
        public long CacheReadTokens { get; set; }
        public long CacheWriteTokens { get; set; }
        public decimal CostUsd { get; set; }
        public int DurationMs { get; set; }
    }

    /// <summary>The model's opinion about a discrepancy. Advice only: an administrator decides.</summary>
    public class DiscrepancyAnalysis
    {
        public int DiscrepancyId { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public string Model { get; set; } = string.Empty;
        public Enums.DiscrepancyCause Cause { get; set; }
        public Enums.DiscrepancyAction RecommendedAction { get; set; }
        public Enums.AnalysisConfidence Confidence { get; set; }
        public string Explanation { get; set; } = string.Empty;
        public string Consequences { get; set; } = string.Empty;
    }
}
