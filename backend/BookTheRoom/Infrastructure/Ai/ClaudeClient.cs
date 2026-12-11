using System.Diagnostics;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Application.Ai;
using Application.Exceptions;
using Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Ai
{
    public class ClaudeClient(
        IOptions<ClaudeSettings> options,
        IAiUsageStore usageStore,
        TimeProvider time,
        ILogger<ClaudeClient> logger,
        HttpClient http) : IAiClient
    {
        // Includes the model's hidden reasoning, so it must be much larger than the visible answer.
        private const int MaxTokens = 6000;
        private const int MaxToolRounds = 6;

        private const string Busy = "The assistant is not available right now. Please try again in a few minutes.";

        private readonly ClaudeSettings _settings = options.Value;

        public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.ApiKey);

        public async Task<AiAnswer> AskAsync(AiRequest request, CancellationToken token = default)
        {
            if (!IsConfigured) throw new AiUnavailableException("The assistant is not configured.");

            var client = CreateClient();
            var messages = request.Messages.Select(m => m.IsUser
                ? (MessageParam)new UserMessageParam { Content = m.Text }
                : new AssistantMessageParam { Content = m.Text }).ToList();

            var cost = 0m;

            for (var round = 0; ; round++)
            {
                await CheckBudget(request.Purpose, token);

                var response = await Send(client, request, messages, isLastRound: round == MaxToolRounds, token);
                cost += await SaveUsage(request.Purpose, response.Message, response.DurationMs);

                var reply = new List<ContentBlockParam>();
                var results = new List<ContentBlockParam>();

                foreach (var block in response.Message.Content)
                {
                    // Everything goes back unchanged, reasoning included: the API verifies it.
                    if (block.TryPickText(out var text)) reply.Add(new TextBlockParam { Text = text.Text });
                    else if (block.TryPickThinking(out var thinking)) reply.Add(new ThinkingBlockParam { Thinking = thinking.Thinking, Signature = thinking.Signature });
                    else if (block.TryPickRedactedThinking(out var redacted)) reply.Add(new RedactedThinkingBlockParam { Data = redacted.Data });
                    else if (block.TryPickToolUse(out var call))
                    {
                        reply.Add(new ToolUseBlockParam { ID = call.ID, Name = call.Name, Input = call.Input });
                        results.Add(await Execute(request, call, token));
                    }
                }

                if (response.Message.StopReason == "tool_use" && results.Count > 0 && round < MaxToolRounds)
                {
                    messages.Add(new AssistantMessageParam { Content = reply });
                    messages.Add(new UserMessageParam { Content = results });
                    continue;
                }

                var answer = string.Join("\n", response.Message.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text)).Trim();

                // "refusal" or a reply that was cut off before any text.
                if (response.Message.StopReason != "end_turn" || answer.Length == 0)
                {
                    logger.LogWarning("The model gave no answer for {Purpose}: {StopReason}.", request.Purpose, response.Message.StopReason?.ToString());
                    throw new AiUnavailableException("The assistant can't answer this. Please try to ask in another way.");
                }

                return new AiAnswer(answer, response.Message.Model.Raw(), cost);
            }
        }

        private AnthropicClient CreateClient() =>
            new() { ApiKey = _settings.ApiKey, Timeout = TimeSpan.FromSeconds(60), MaxRetries = 2, HttpClient = http };

        private async Task CheckBudget(string purpose, CancellationToken token)
        {
            var isOver = await usageStore.GetCostTodayAsync(null, token) >= _settings.DailyBudgetUsd ||
                         (AiPurposes.Guest.Contains(purpose) && await GuestCostToday(token) >= _settings.ChatDailyBudgetUsd);

            if (!isOver) return;

            logger.LogWarning("The daily budget of the language model is spent ({Purpose}).", purpose);
            throw new AiUnavailableException("The assistant has reached its limit for today. Please come back tomorrow.");
        }

        private async Task<decimal> GuestCostToday(CancellationToken token)
        {
            var cost = 0m;
            foreach (var purpose in AiPurposes.Guest) cost += await usageStore.GetCostTodayAsync(purpose, token);
            return cost;
        }

        private async Task<(Message Message, int DurationMs)> Send(
            AnthropicClient client, AiRequest request, List<MessageParam> messages, bool isLastRound, CancellationToken token)
        {
            var watch = Stopwatch.StartNew();

            try
            {
                var message = await client.Messages.Create(CreateParameters(request, messages, isLastRound), token);

                return (message, (int)watch.ElapsedMilliseconds);
            }
            catch (AnthropicApiException ex)
            {
                // The text of the error may be useful (a wrong key, no credit, an unknown model), so it is logged, but not shown.
                logger.LogError("The Claude API answered {StatusCode}: {Message}", (int)ex.StatusCode, ex.Message);
                throw new AiUnavailableException(Busy, ex);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogError(ex, "The Claude API is not reachable.");
                throw new AiUnavailableException(Busy, ex);
            }
        }

        private MessageCreateParams CreateParameters(AiRequest request, List<MessageParam> messages, bool isLastRound)
        {
            var output = new OutputConfig
            {
                Effort = request.Effort switch { AiEffort.Low => Effort.Low, AiEffort.Medium => Effort.Medium, _ => Effort.High }
            };

            // Optional properties are set only when needed: the SDK sends an assigned null, and the API rejects it.
            if (request.OutputSchema is JsonElement schema)
                output = output with { Format = new JsonOutputFormat { Schema = schema.EnumerateObject().ToDictionary(p => p.Name, p => p.Value) } };

            var parameters = new MessageCreateParams
            {
                Model = AiPurposes.Guest.Contains(request.Purpose) && !string.IsNullOrWhiteSpace(_settings.ChatModel) ? _settings.ChatModel : _settings.Model,
                MaxTokens = MaxTokens,
                // The tools and the instructions are the same every time: cached, they cost a fraction of the price.
                System = new List<TextBlockParam> { new() { Text = request.System, CacheControl = new CacheControlEphemeral() } },
                Messages = messages,
                // Every step with a tool repeats the whole conversation: from the cache it costs a twentieth of the price.
                CacheControl = new CacheControlEphemeral(),
                OutputConfig = output
            };

            if (request.Tools is null) return parameters;

            parameters = parameters with { Tools = request.Tools.Select(t => (ToolUnion)ToTool(t)).ToList() };

            return isLastRound ? parameters with { ToolChoice = new ToolChoiceNone() } : parameters;
        }

        private static Tool ToTool(AiTool tool) => new()
        {
            Name = tool.Name,
            Description = tool.Description,
            InputSchema = new() { Properties = tool.Properties.EnumerateObject().ToDictionary(p => p.Name, p => p.Value), Required = tool.Required }
        };

        private async Task<ToolResultBlockParam> Execute(AiRequest request, ToolUseBlock call, CancellationToken token)
        {
            var tool = request.Tools?.FirstOrDefault(t => t.Name == call.Name);

            if (tool is null) return new ToolResultBlockParam { ToolUseID = call.ID, Content = "There is no such tool.", IsError = true };

            try
            {
                return new ToolResultBlockParam { ToolUseID = call.ID, Content = await tool.Execute(System.Text.Json.JsonSerializer.SerializeToElement(call.Input), token) };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The model can apologise or try other arguments; the guest should not see a failure of the whole chat.
                logger.LogWarning(ex, "The tool {Tool} failed.", call.Name);
                return new ToolResultBlockParam { ToolUseID = call.ID, Content = "The tool failed. Do not guess its result.", IsError = true };
            }
        }

        private async Task<decimal> SaveUsage(string purpose, Message message, int durationMs)
        {
            var model = message.Model.Raw();
            var usage = new AiUsage
            {
                CreatedAt = time.GetUtcNow(),
                Purpose = purpose,
                Model = model,
                InputTokens = message.Usage.InputTokens,
                OutputTokens = message.Usage.OutputTokens,
                CacheReadTokens = message.Usage.CacheReadInputTokens ?? 0,
                CacheWriteTokens = message.Usage.CacheCreationInputTokens ?? 0,
                DurationMs = durationMs
            };
            usage.CostUsd = AiPrices.Calculate(usage);

            // The money is spent even if the guest has closed the page.
            await usageStore.AddAsync(usage, CancellationToken.None);
            return usage.CostUsd;
        }
    }

    /// <summary>Prices per million tokens, checked in November 2026. Update them when the model changes.</summary>
    public static class AiPrices
    {
        private sealed record Price(decimal Input, decimal Output, decimal CacheRead);

        private static readonly Dictionary<string, Price> Prices = new()
        {
            ["claude-opus-5-5"] = new(4m, 20m, 0.20m),
            ["claude-sonnet-5-5"] = new(2m, 10m, 0.10m),
            // For prompts up to 100,000 tokens; ours are many times shorter.
            ["claude-haiku-5-5"] = new(0.10m, 0.50m, 0.01m)
        };

        public static decimal Calculate(AiUsage usage)
        {
            // An unknown model is counted as the most expensive one, so that the budget can only be too strict.
            var price = Prices.FirstOrDefault(p => usage.Model.StartsWith(p.Key)).Value ?? Prices.Values.MaxBy(p => p.Output)!;

            return (usage.InputTokens * price.Input +
                    usage.OutputTokens * price.Output +
                    usage.CacheReadTokens * price.CacheRead +
                    usage.CacheWriteTokens * price.Input * 1.25m) / 1_000_000m;
        }
    }
}
