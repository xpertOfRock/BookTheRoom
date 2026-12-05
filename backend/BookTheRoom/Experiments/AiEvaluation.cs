using System.Text.Json;
using Application.Ai;
using Application.Consistency;
using Application.Exceptions;
using Application.Settings;
using Core.Entities;
using Core.Enums;
using Infrastructure.Ai;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Experiments
{
    /// <summary>
    /// How well a model explains discrepancies. The cause is known, because each case is built from it.
    /// Uses the real API and costs money:
    ///   Claude__ApiKey=... dotnet run --project Experiments -c Release -- ai (output folder) (model) (model) ...
    /// </summary>
    public static class AiEvaluation
    {
        private const int Variants = 3;
        private const decimal BudgetUsd = 1.5m;

        private sealed record Case(string Name, int Variant, DiscrepancyEvidence Evidence, DiscrepancyCause Cause, DiscrepancyAction[] Actions);

        private sealed class MemoryUsage : IAiUsageStore
        {
            private readonly List<AiUsage> _usages = new();
            public Task<decimal> GetCostTodayAsync(string? purpose = null, CancellationToken token = default) { lock (_usages) return Task.FromResult(_usages.Sum(u => u.CostUsd)); }
            public Task AddAsync(AiUsage usage, CancellationToken token = default) { lock (_usages) _usages.Add(usage); return Task.CompletedTask; }
        }

        public static async Task RunAsync(string output, string[] models)
        {
            var key = Environment.GetEnvironmentVariable("Claude__ApiKey") ?? throw new InvalidOperationException("Claude__ApiKey is not set.");
            using var logging = LoggerFactory.Create(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            var usage = new MemoryUsage();
            var cases = CreateCases();
            var rows = new List<object>();

            foreach (var model in models)
            {
                var settings = Options.Create(new ClaudeSettings { ApiKey = key, Model = model, DailyBudgetUsd = BudgetUsd });
                var analyst = new DiscrepancyAnalyst(new ClaudeClient(settings, usage, TimeProvider.System, logging.CreateLogger<ClaudeClient>(), http));
                var results = new List<(Case Case, AnalystOpinion? Opinion, double Seconds)>();

                // The first request fills the cache for the others.
                results.Add(await Ask(analyst, cases[0]));
                await Parallel.ForEachAsync(cases.Skip(1), new ParallelOptions { MaxDegreeOfParallelism = 3 }, async (c, _) =>
                {
                    var result = await Ask(analyst, c);
                    lock (results) results.Add(result);
                });

                foreach (var (c, opinion, seconds) in results.OrderBy(r => cases.IndexOf(r.Case)))
                {
                    var causeCorrect = opinion?.Cause == c.Cause;
                    var actionCorrect = opinion is not null && c.Actions.Contains(opinion.Action);

                    rows.Add(new
                    {
                        model, @case = c.Name, c.Variant, type = c.Evidence.Type.ToString(), expectedCause = c.Cause.ToString(), expectedActions = c.Actions.Select(a => a.ToString()),
                        cause = opinion?.Cause.ToString(), action = opinion?.Action.ToString(), confidence = opinion?.Confidence.ToString(), causeCorrect, actionCorrect,
                        seconds = Math.Round(seconds, 2), cost = opinion?.CostUsd, opinion?.Explanation, opinion?.Consequences
                    });

                    if (!causeCorrect || !actionCorrect)
                        Console.WriteLine($"  {model} {c.Name} #{c.Variant}: {opinion?.Cause} / {opinion?.Action} ({opinion?.Confidence}), expected {c.Cause} / {string.Join(" or ", c.Actions)}");
                }

                var answered = results.Where(r => r.Opinion is not null).ToList();
                Console.WriteLine($"{model}: cause {answered.Count(r => r.Opinion!.Cause == r.Case.Cause)}/{cases.Count}, action {answered.Count(r => r.Case.Actions.Contains(r.Opinion!.Action))}/{cases.Count}, " +
                                  $"${answered.Sum(r => r.Opinion!.CostUsd):0.0000}, median {answered.Select(r => r.Seconds).Order().ElementAt(answered.Count / 2):0.0} s");
            }

            // What the administrator would get without any model: the first button.
            Console.WriteLine($"first allowed action: {cases.Count(c => c.Actions.Contains(ConsistencyRules.AllowedActions(c.Evidence.Type)[0]))}/{cases.Count}");

            File.WriteAllText(Path.Combine(output, "ai.json"), JsonSerializer.Serialize(rows, new JsonSerializerOptions
            {
                WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }));
            Console.WriteLine($"spent ${await usage.GetCostTodayAsync():0.0000}");
        }

        private static async Task<(Case, AnalystOpinion?, double)> Ask(DiscrepancyAnalyst analyst, Case c)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { return (c, await analyst.AnalyseAsync(c.Evidence), watch.Elapsed.TotalSeconds); }
            catch (AiUnavailableException ex)
            {
                Console.WriteLine($"  no answer for {c.Name} #{c.Variant}: {ex.Message}");
                return (c, null, watch.Elapsed.TotalSeconds);
            }
        }

        private static List<Case> CreateCases()
        {
            var cases = new List<Case>();

            for (var variant = 1; variant <= Variants; variant++)
            {
                var random = new Random(variant);
                var partner = variant % 2 == 0 ? "partner2" : "partner1";
                var id = random.Next(100, 900);
                var other = id + random.Next(1, 20);
                var created = TimeSpan.FromMinutes(random.Next(200, 3000));
                var changed = TimeSpan.FromMinutes(random.Next(4, 40));
                var seen = changed - TimeSpan.FromMinutes(1);
                var report = TimeSpan.FromSeconds(random.Next(5, 60));
                var competitor = $"order No. {other}, {(variant == 3 ? "Active" : "Awaiting")}, made by {(variant == 2 ? "partner1" : "the site")}";

                EvidenceEvent Sent(string type, string status, string reason, TimeSpan ago) => new(type, $"status {status}, reason {reason}", ago, ago - TimeSpan.FromSeconds(1));
                string Order(string status, string seller) => $"No. {id}, {status}, created {created.TotalHours:0.#} hours ago by {seller}";
                var sold = Sent("order.confirmed", "Awaiting", "ChannelBooking", created);

                void Add(string name, DiscrepancyType type, string description, string site, string otherState, string? order, string? competing,
                    List<EvidenceEvent> events, TimeSpan? lastReport, List<string> failed, int attempts, DiscrepancyCause cause, params DiscrepancyAction[] actions) =>
                    cases.Add(new Case(name, variant, new DiscrepancyEvidence(type, description, site, otherState,
                        type is DiscrepancyType.PaidButClosed or DiscrepancyType.ConfirmedButUnpaid ? null : partner,
                        seen, attempts, order, competing, events, lastReport, failed), cause, actions));

                const string noOrder = "The partner has sold the room, but there is no order for it on the site.";
                const string waiting = "The partner's guest has been waiting for a confirmation for too long.";
                const string closed = "The order is closed, but the partner still shows the reservation as confirmed.";
                const string canSell = "The room is occupied, but the partner can still offer it to guests.";

                Add("deleted order, free room", DiscrepancyType.ReservationWithoutOrder, noOrder, "No such order", "Reservation is Confirmed", null, null,
                    [sold], report, [], 0, DiscrepancyCause.OrderDeleted, DiscrepancyAction.AskPartnerToRepeat);
                Add("deleted order, room sold again", DiscrepancyType.ReservationWithoutOrder, noOrder, "No such order", "Reservation is Confirmed", null, competitor,
                    [sold], report, [], 0, DiscrepancyCause.OrderDeleted, DiscrepancyAction.RejectReservation);
                Add("no trace of the order", DiscrepancyType.ReservationWithoutOrder, noOrder, "No such order", "Reservation is Confirmed", null, null,
                    [], report, [], 0, DiscrepancyCause.Unknown, DiscrepancyAction.AskPartnerToRepeat);
                Add("lost request, free room", DiscrepancyType.RequestNotAnswered, waiting, "No such order", "Reservation is Pending", null, null,
                    [], report, [], 3, DiscrepancyCause.RequestLost, DiscrepancyAction.AskPartnerToRepeat);
                Add("lost request, room sold", DiscrepancyType.RequestNotAnswered, waiting, "No such order", "Reservation is Pending", null, competitor,
                    [], report, [], 3, DiscrepancyCause.RequestLost, DiscrepancyAction.RejectReservation);
                Add("failed request", DiscrepancyType.RequestNotAnswered, waiting, "No such order", "Reservation is Pending", null, null,
                    [], report, ["booktheroom.channel-requests: channel.reservation.requested, error: Timeout during reading attempt"], 3,
                    DiscrepancyCause.ProcessingFailed, DiscrepancyAction.AskPartnerToRepeat);
                Add("closed past the application", DiscrepancyType.ReservationOutdated, closed, $"Order {id} is Closed", "Reservation is Confirmed", Order("Closed", partner), null,
                    [sold], report, [], 3, DiscrepancyCause.ChangedWithoutEvent, DiscrepancyAction.ResendOrderState);
                Add("event not sent", DiscrepancyType.ReservationOutdated, closed, $"Order {id} is Closed", "Reservation is Confirmed", Order("Closed", partner), null,
                    [sold, new EvidenceEvent("order.closed", "status Closed, reason Manual", changed, null)], report, [], 1,
                    DiscrepancyCause.EventNotSent, DiscrepancyAction.ResendOrderState, DiscrepancyAction.Ignore);
                Add("partner failed to process", DiscrepancyType.StaleBlock, "The room is free, but the partner doesn't sell it.", $"Order {id} is Closed", "Room is occupied", Order("Closed", "the site"), null,
                    [Sent("order.confirmed", "Awaiting", "PaymentSucceeded", created), Sent("order.closed", "Closed", "Manual", changed)], report,
                    [$"{partner}.inbound: order.closed, error: deadlock detected"], 0, DiscrepancyCause.ProcessingFailed, DiscrepancyAction.ResendOrderState);
                Add("silent partner", DiscrepancyType.MissingBlock, canSell, $"Order {id} is Awaiting", "Room is free", Order("Awaiting", "the site"), null,
                    [Sent("order.confirmed", "Awaiting", "PaymentSucceeded", changed)], changed + TimeSpan.FromMinutes(15), [], 1,
                    DiscrepancyCause.PartnerUnavailable, DiscrepancyAction.ResendOrderState, DiscrepancyAction.Ignore);
                Add("booked past the application", DiscrepancyType.MissingBlock, canSell, $"Order {id} is Awaiting", "Room is free", Order("Awaiting", "the site"), null,
                    [], report, [], 3, DiscrepancyCause.ChangedWithoutEvent, DiscrepancyAction.ResendOrderState);
                Add("charged, but closed", DiscrepancyType.PaidButClosed, "The guest's card was charged, but the order is closed.", $"Order {id} is Closed", "Payment is successful", Order("Closed", "the site"),
                    variant == 2 ? competitor : null, [Sent("order.reserved", "PendingPayment", "Reserved", created), Sent("order.closed", "Closed", "PaymentNotReceived", created - TimeSpan.FromMinutes(16))],
                    null, [], 0, DiscrepancyCause.PaymentMismatch, DiscrepancyAction.RefundPayment);
                Add("confirmed, but not paid", DiscrepancyType.ConfirmedButUnpaid, "The order is confirmed, but there is no payment for it.", $"Order {id} is Awaiting", "No successful payment", Order("Awaiting", "the site"), null,
                    [Sent("order.reserved", "PendingPayment", "Reserved", created), Sent("order.confirmed", "Awaiting", "PaymentReconciled", created - TimeSpan.FromMinutes(16))],
                    null, [], 0, DiscrepancyCause.PaymentMismatch, DiscrepancyAction.CloseOrder);
            }

            return cases;
        }
    }
}
