using System.Net;
using System.Text;
using System.Text.Json;
using Application.Ai;
using Application.Exceptions;
using Application.Settings;
using Core.Entities;
using Infrastructure.Ai;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests.ExternalServices
{
    /// <summary>The Claude client against canned answers of the API: no network and no money.</summary>
    public class ClaudeClientTests
    {
        private sealed class StubHandler(params string[] answers) : HttpMessageHandler
        {
            public List<JsonElement> Requests { get; } = new();
            public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Requests.Add(JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token)).RootElement);
                var answer = answers[Math.Min(Requests.Count, answers.Length) - 1];
                return new HttpResponseMessage(Status) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
            }
        }

        private sealed class UsageStore : IAiUsageStore
        {
            public List<AiUsage> Saved { get; } = new();
            public decimal SpentBefore { get; init; }

            public Task<decimal> GetCostTodayAsync(string? purpose = null, CancellationToken token = default) =>
                Task.FromResult(SpentBefore + Saved.Where(u => purpose is null || u.Purpose == purpose).Sum(u => u.CostUsd));

            public Task AddAsync(AiUsage usage, CancellationToken token = default)
            {
                Saved.Add(usage);
                return Task.CompletedTask;
            }
        }

        private static string Answer(string content, string stopReason = "end_turn") => $$$"""
            {"id":"msg_1","type":"message","role":"assistant","model":"claude-opus-5-5","content":[{{{content}}}],"stop_reason":"{{{stopReason}}}","stop_sequence":null,
             "usage":{"input_tokens":1000,"output_tokens":500,"cache_read_input_tokens":2000,"cache_creation_input_tokens":0}}
            """;

        private static string Text(string text) => $$"""{"type":"text","text":"{{text}}","citations":null}""";
        private const string Thinking = """{"type":"thinking","thinking":"","signature":"c2ln"}""";
        private const string ToolCall = """{"type":"tool_use","id":"tu_1","name":"add","input":{"a":2,"b":3},"caller":{"type":"direct"}}""";

        private static ClaudeClient Create(StubHandler handler, UsageStore? store = null, string? key = "test-key") => new(
            Options.Create(new ClaudeSettings { ApiKey = key, DailyBudgetUsd = 0.5m, ChatDailyBudgetUsd = 0.3m }),
            store ?? new UsageStore(), TimeProvider.System, NullLogger<ClaudeClient>.Instance, new HttpClient(handler));

        [Theory]
        [InlineData(AiPurposes.Chat, "claude-haiku-5-5")]
        [InlineData(AiPurposes.Discrepancy, "claude-opus-5-5")]
        public async Task Chat_CanUseItsOwnModel(string purpose, string expected)
        {
            var handler = new StubHandler(Answer(Text("Hello")));
            var settings = Options.Create(new ClaudeSettings { ApiKey = "k", ChatModel = "claude-haiku-5-5" });

            await new ClaudeClient(settings, new UsageStore(), TimeProvider.System, NullLogger<ClaudeClient>.Instance, new HttpClient(handler)).AskAsync(Question(purpose));

            Assert.Equal(expected, handler.Requests.Single().GetProperty("model").GetString());
        }

        private static AiRequest Question(string purpose = AiPurposes.Chat, AiTool[]? tools = null, JsonElement? schema = null) =>
            new(purpose, "Instructions", [new AiMessage(true, "Hi")], AiEffort.Low, tools, schema);

        private static AiTool Add(Func<JsonElement, string> execute) => new("add", "Adds numbers",
            JsonSerializer.SerializeToElement(new { a = new { type = "integer" }, b = new { type = "integer" } }), ["a", "b"], (input, _) => Task.FromResult(execute(input)));

        [Fact]
        public async Task Answer_IsReturned_WithItsPrice()
        {
            var store = new UsageStore();
            var handler = new StubHandler(Answer(Thinking + "," + Text("Hello")));

            var answer = await Create(handler, store).AskAsync(Question());

            Assert.Equal("Hello", answer.Text);
            // 1000 * $4 + 500 * $20 + 2000 * $0.2 per million
            Assert.Equal(0.0144m, answer.CostUsd);
            var usage = Assert.Single(store.Saved);
            Assert.Equal((AiPurposes.Chat, "claude-opus-5-5", 0.0144m), (usage.Purpose, usage.Model, usage.CostUsd));
        }

        [Fact]
        public async Task CheaperModel_IsCountedByItsOwnPrice()
        {
            var answer = await Create(new StubHandler(Answer(Text("Hello")).Replace("claude-opus-5-5", "claude-haiku-5-5"))).AskAsync(Question());

            // 1000 * $0.1 + 500 * $0.5 + 2000 * $0.01 per million
            Assert.Equal(("claude-haiku-5-5", 0.00037m), (answer.Model, answer.CostUsd));
        }

        [Fact]
        public async Task Request_HasCachedInstructions_EffortAndSchema()
        {
            var handler = new StubHandler(Answer(Text("{}")));

            await Create(handler).AskAsync(Question(schema: JsonSerializer.SerializeToElement(new { type = "object", additionalProperties = false })));

            var request = Assert.Single(handler.Requests);
            Assert.Equal("claude-opus-5-5", request.GetProperty("model").GetString());
            Assert.Equal("ephemeral", request.GetProperty("system")[0].GetProperty("cache_control").GetProperty("type").GetString());
            Assert.Equal("low", request.GetProperty("output_config").GetProperty("effort").GetString());
            Assert.Equal("json_schema", request.GetProperty("output_config").GetProperty("format").GetProperty("type").GetString());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Request_HasNoNulls_BecauseTheApiRejectsThem(bool withTools)
        {
            var handler = new StubHandler(Answer(Text("Hello")));

            await Create(handler).AskAsync(Question(tools: withTools ? [Add(_ => "5")] : null));

            Assert.DoesNotContain(":null", handler.Requests.Single().GetRawText());
        }

        [Fact]
        public async Task Tool_IsExecuted_AndItsResultIsSentBack_WithTheReasoningUnchanged()
        {
            var handler = new StubHandler(Answer(Thinking + "," + ToolCall, "tool_use"), Answer(Text("It is 5")));
            var store = new UsageStore();

            var answer = await Create(handler, store).AskAsync(Question(tools: [Add(i => (i.GetProperty("a").GetInt32() + i.GetProperty("b").GetInt32()).ToString())]));

            Assert.Equal("It is 5", answer.Text);
            Assert.Equal(2, store.Saved.Count);
            Assert.Equal(0.0288m, answer.CostUsd);

            var messages = handler.Requests[1].GetProperty("messages");
            var reply = messages[1].GetProperty("content");
            Assert.Equal("c2ln", reply[0].GetProperty("signature").GetString());
            Assert.Equal("tu_1", reply[1].GetProperty("id").GetString());
            var result = messages[2].GetProperty("content")[0];
            Assert.Equal(("tu_1", "5"), (result.GetProperty("tool_use_id").GetString(), result.GetProperty("content").GetString()));
        }

        [Fact]
        public async Task FailedTool_DoesNotBreakTheAnswer()
        {
            var handler = new StubHandler(Answer(ToolCall, "tool_use"), Answer(Text("Sorry")));

            var answer = await Create(handler).AskAsync(Question(tools: [Add(_ => throw new InvalidOperationException("secret connection string"))]));

            Assert.Equal("Sorry", answer.Text);
            var result = handler.Requests[1].GetProperty("messages")[2].GetProperty("content")[0];
            Assert.True(result.GetProperty("is_error").GetBoolean());
            Assert.DoesNotContain("secret", result.GetProperty("content").GetString());
        }

        [Fact]
        public async Task EndlessToolCalls_AreStopped()
        {
            var handler = new StubHandler(Answer(ToolCall, "tool_use"));
            var rounds = 0;

            // The stub keeps calling the tool even when it is forbidden to.
            await Assert.ThrowsAsync<AiUnavailableException>(() => Create(handler).AskAsync(Question(tools: [Add(_ => { rounds++; return "5"; })])));

            Assert.Equal(7, rounds);
            Assert.Equal("none", handler.Requests[6].GetProperty("tool_choice").GetProperty("type").GetString());
        }

        [Theory]
        [InlineData(0.5, AiPurposes.Discrepancy, false)]
        [InlineData(0.49, AiPurposes.Discrepancy, true)]
        [InlineData(0.3, AiPurposes.Chat, false)]
        [InlineData(0.3, AiPurposes.Discrepancy, true)]
        public async Task SpentBudget_StopsRequests_ButChatLeavesMoneyForTheAdministrator(double spent, string purpose, bool isAllowed)
        {
            var handler = new StubHandler(Answer(Text("Hello")));
            var client = Create(handler, new UsageStore { SpentBefore = (decimal)spent });

            if (isAllowed) await client.AskAsync(Question(purpose));
            else await Assert.ThrowsAsync<AiUnavailableException>(() => client.AskAsync(Question(purpose)));

            Assert.Equal(isAllowed ? 1 : 0, handler.Requests.Count);
        }

        [Theory]
        [InlineData("refusal")]
        [InlineData("max_tokens")]
        public async Task NoUsableAnswer_IsReportedPolitely_AndStillPaid(string stopReason)
        {
            var store = new UsageStore();

            await Assert.ThrowsAsync<AiUnavailableException>(() => Create(new StubHandler(Answer(Text("part"), stopReason)), store).AskAsync(Question()));

            Assert.Single(store.Saved);
        }

        [Fact]
        public async Task ErrorOfTheApi_DoesNotReachTheGuest()
        {
            var handler = new StubHandler("""{"type":"error","error":{"type":"authentication_error","message":"invalid key sk-ant-123"}}""") { Status = HttpStatusCode.Unauthorized };

            var error = await Assert.ThrowsAsync<AiUnavailableException>(() => Create(handler).AskAsync(Question()));

            Assert.DoesNotContain("sk-ant", error.Message);
        }

        [Fact]
        public async Task WithoutKey_NothingIsSent()
        {
            var handler = new StubHandler(Answer(Text("Hello")));
            var client = Create(handler, key: "");

            Assert.False(client.IsConfigured);
            await Assert.ThrowsAsync<AiUnavailableException>(() => client.AskAsync(Question()));
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public void UnknownModel_IsCountedAsTheMostExpensive() =>
            Assert.Equal(24m, AiPrices.Calculate(new AiUsage { Model = "claude-something-new", InputTokens = 1_000_000, OutputTokens = 1_000_000 }));
    }
}
