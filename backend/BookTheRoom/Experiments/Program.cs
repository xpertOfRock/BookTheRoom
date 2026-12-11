using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Application.Messaging;
using Core.Enums;
using DotNet.Testcontainers.Builders;
using Experiments;
using Infrastructure.Consistency;
using Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PartnerChannel;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

// Measurements for the thesis. Everything runs in temporary containers; the real databases are not touched.
//   dotnet run --project Experiments -c Release -- <output folder>
// The language model is evaluated separately, because it costs money: see AiEvaluation.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

if (args is ["ai", var folder, .. var models])
{
    await AiEvaluation.RunAsync(Directory.CreateDirectory(folder).FullName, models);
    return;
}

if (args is ["guard", var guardFolder, .. var site])
{
    await GuardEvaluation.RunAsync(Directory.CreateDirectory(guardFolder).FullName, site.FirstOrDefault() ?? "https://localhost:6061/api/assistant");
    return;
}

var output = Directory.CreateDirectory(args.FirstOrDefault() ?? "results").FullName;

await using var postgres = new PostgreSqlBuilder().WithImage("postgres:18").WithCommand("-c", "max_connections=400")
    .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("pg_isready", "-U", "postgres")).Build();
await using var rabbit = new RabbitMqBuilder().WithImage("rabbitmq:4.1-management").WithUsername("test").WithPassword("test").Build();
await Task.WhenAll(postgres.StartAsync(), rabbit.StartAsync());

var naiveStores = new Stores(postgres.GetConnectionString(), "naive");
var protectedStores = new Stores(postgres.GetConnectionString(), "protected");
await naiveStores.CreateAsync(withConstraints: false);
await protectedStores.CreateAsync(withConstraints: true);

await RunFaults();
await RunMonitor();
await RunLatency();
Console.WriteLine("Results: " + output);

// 1. The same demand with a growing share of crashes and repeated deliveries.
async Task RunFaults()
{
    const int Operations = 400, Workers = 12, Seeds = 10;
    var rows = new List<object>();

    foreach (var probability in new[] { 0, 0.05, 0.1, 0.2 })
    foreach (var variant in new[] { "naive", "protected" })
    for (var seed = 1; seed <= Seeds; seed++)
    {
        var stores = variant == "naive" ? naiveStores : protectedStores;
        await stores.ClearAsync();

        // The plan depends only on the seed: both variants get the same requests in the same order.
        var plan = new Random(seed);
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var operations = Enumerable.Range(0, Operations).Select(_ =>
        {
            var checkIn = start.AddDays(plan.Next(14));
            return (Seller: plan.Next(3), IsCancellation: plan.NextDouble() < 0.15, Stay: new Stay(1 + plan.Next(Stores.Rooms), checkIn, checkIn.AddDays(1 + plan.Next(3))));
        }).ToList();

        var chance = new Chance(seed * 1000);
        var network = new Network(chance, probability);
        IBookingSystem system = variant == "naive"
            ? new NaiveSystem(stores, network, chance, probability)
            : new ProtectedSystem(stores, network, chance, probability, TimeProvider.System);

        using var stop = new CancellationTokenSource();
        var outbox = (system as ProtectedSystem)?.RunOutboxAsync(stop.Token) ?? Task.CompletedTask;

        await Parallel.ForEachAsync(operations, new ParallelOptions { MaxDegreeOfParallelism = Workers }, async (operation, _) =>
        {
            var partner = Stores.Partners[Math.Max(0, operation.Seller - 1)];
            await (operation switch
            {
                { IsCancellation: true, Seller: 0 } => system.CancelOnSiteAsync(),
                { IsCancellation: true } => system.CancelAtPartnerAsync(partner),
                { Seller: 0 } => system.SellOnSiteAsync(operation.Stay),
                _ => system.SellAtPartnerAsync(partner, operation.Stay)
            });
        });

        stop.Cancel();
        await outbox;
        await system.SettleAsync();

        var state = await Measurement.TakeAsync(stores, DateTimeOffset.UtcNow);
        rows.Add(new { probability, variant, seed, state.Confirmed, state.DoubleBookings, state.Discrepancies, state.DuplicateOrders, system.LostMessages, network.Dead });
        Console.WriteLine($"faults {probability:P0} {variant,-9} seed {seed,2}: {state} lost {system.LostMessages} dead {network.Dead}");
    }

    Save("faults", rows);
}

// 2. Data changed past the application (a bug, a manual edit, a lost row): with the monitor and without it.
//    The clock is simulated: an audit every minute, as in the application.
async Task RunMonitor()
{
    const int Seeds = 5, FaultsOfEachKind = 10;
    var rows = new List<object>();

    for (var seed = 1; seed <= Seeds; seed++)
    foreach (var withMonitor in new[] { false, true })
    {
        await protectedStores.ClearAsync();
        var time = new SimulatedTime();
        var chance = new Chance(seed);
        var network = new Network(chance, 0);
        var system = new ProtectedSystem(protectedStores, network, chance, 0, time);
        var start = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(60);

        for (var i = 0; i < 2 * Stores.Rooms; i++)
            await system.SellAtPartnerAsync(Stores.Partners[i % 2], new Stay(1 + i % Stores.Rooms, start.AddDays(i / Stores.Rooms * 3), start.AddDays(i / Stores.Rooms * 3 + 2)));
        await system.SettleAsync();

        await using (var main = protectedStores.Main())
        {
            // The first reports of the partners, so that the monitor is in its normal state.
            if (withMonitor) await system.Auditor(main).RequestAuditAsync();
        }
        await system.SettleAsync();

        List<int> orderIds;
        await using (var main = protectedStores.Main()) orderIds = await main.Orders.OrderBy(o => o.Id).Select(o => o.Id).ToListAsync();

        var schedule = Enumerable.Range(0, 3 * FaultsOfEachKind)
            .Select(i => (Kind: new[] { "lost-order", "silent-close", "silent-booking" }[i % 3], At: time.GetUtcNow() + TimeSpan.FromSeconds(chance.Next(600)), Order: orderIds[i]))
            .OrderBy(f => f.At).ToList();

        var injected = new List<(string Kind, DateTimeOffset At, int OrderId, Guid? ReservationId)>();

        async Task InjectUntil(DateTimeOffset moment)
        {
            foreach (var fault in schedule.Skip(injected.Count).TakeWhile(f => f.At <= moment).ToList())
            {
                time.SetUtcNow(fault.At);
                await using var main = protectedStores.Main();
                var faults = new FaultInjector(main, new OrderTransitionService(new UnitOfWork(null!, main)), time);
                var orderId = fault.Order;
                var reservationId = await main.Orders.Where(o => o.Id == orderId).Select(o => o.ChannelReservationId).SingleAsync();

                switch (fault.Kind)
                {
                    case "lost-order": await faults.LoseOrderAsync(orderId); break;
                    case "silent-close": await faults.CloseSilentlyAsync(orderId); break;
                    default:
                        await faults.BookSilentlyAsync();
                        (orderId, reservationId) = (await main.Orders.MaxAsync(o => o.Id), null);
                        break;
                }
                injected.Add((fault.Kind, fault.At, orderId, reservationId));
            }
        }

        var audit = time.GetUtcNow();

        for (var minute = 1; minute <= 20; minute++)
        {
            audit += TimeSpan.FromMinutes(1);
            await InjectUntil(audit);
            time.SetUtcNow(audit);
            if (!withMonitor) continue;

            await using (var main = protectedStores.Main()) await system.Auditor(main).RequestAuditAsync();
            await system.SettleAsync();
        }

        var afterAutomatic = await Measurement.TakeAsync(protectedStores, time.GetUtcNow());

        // What is left needs a decision. The administrator restores every lost order.
        if (withMonitor)
        {
            await using (var main = protectedStores.Main())
            {
                var service = new ConsistencyService(main, new DiscrepancyRepair(main), null!, null!, Options.Create(new RabbitMqSettings()), null!, null!, null!, null!, time);
                foreach (var d in await main.Discrepancies.Where(d => d.Status == DiscrepancyStatus.Open).Select(d => new { d.Id, d.Type }).ToListAsync())
                    if (d.Type == DiscrepancyType.ReservationWithoutOrder) await service.ApplyAsync(d.Id, DiscrepancyAction.AskPartnerToRepeat, "admin");
            }
            await system.SettleAsync();
        }

        var final = await Measurement.TakeAsync(protectedStores, time.GetUtcNow());

        await using var result = protectedStores.Main();
        var discrepancies = await result.Discrepancies.AsNoTracking().ToListAsync();

        foreach (var fault in injected)
        {
            var found = discrepancies.Where(d => d.OrderId == fault.OrderId || (fault.ReservationId is not null && d.ReservationId == fault.ReservationId)).ToList();
            var resolved = found.Count > 0 && found.All(d => d.Status == DiscrepancyStatus.Resolved);
            rows.Add(new
            {
                seed, withMonitor, fault.Kind, detected = found.Count > 0, resolvedAutomatically = resolved,
                detectionSeconds = found.Count > 0 ? (found.Min(d => d.FirstSeenAt) - fault.At).TotalSeconds : (double?)null,
                recoverySeconds = resolved ? (found.Max(d => d.ResolvedAt!.Value) - fault.At).TotalSeconds : (double?)null,
                discrepanciesLeft = afterAutomatic.Discrepancies, discrepanciesAfterAdmin = final.Discrepancies, doubleBookings = final.DoubleBookings
            });
        }

        Console.WriteLine($"monitor {withMonitor,-5} seed {seed}: left {afterAutomatic.Discrepancies}, after admin {final.Discrepancies}, double bookings {final.DoubleBookings}");
    }

    Save("monitor", rows);
}

// 3. The price of reliability: how long the guest waits while a booking is being stored.
async Task RunLatency()
{
    const int Warmup = 200, Measured = 1500;
    var rows = new List<object>();
    var settings = Options.Create(new RabbitMqSettings
    {
        Host = rabbit.Hostname, Port = rabbit.GetMappedPublicPort(5672), UserName = "test", Password = "test", Partners = Stores.Partners
    });

    // One publisher sends one message at a time. Requests of a real application would not wait for each other,
    // so every parallel worker gets its own connection.
    var publishers = new ConcurrentBag<RabbitMqPublisher>(Enumerable.Range(0, 8).Select(_ => new RabbitMqPublisher(settings)));
    foreach (var warm in publishers)
        await warm.PublishAsync(new MessageEnvelope(Guid.NewGuid(), 0, EventTypes.OrderConfirmed, DateTimeOffset.UtcNow, "{}"));

    foreach (var parallel in new[] { 1, 8 })
    for (var round = 1; round <= 3; round++)
    foreach (var variant in round % 2 == 1 ? new[] { "direct", "outbox" } : ["outbox", "direct"])
    {
        await protectedStores.ClearAsync();
        var times = new double[Warmup + Measured];
        var total = new Stopwatch();
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);

        async Task Book(int i)
        {
            // A different room and dates every time: no conflicts, only the cost of storing.
            var stay = new Stay(1 + i % Stores.Rooms, start.AddDays(i / Stores.Rooms * 2), start.AddDays(i / Stores.Rooms * 2 + 1));
            var order = NaiveSystem.NewOrder(protectedStores.HotelId, stay, null);
            var watch = Stopwatch.StartNew();

            await using var context = protectedStores.Main();
            var unitOfWork = new UnitOfWork(null!, context);
            await unitOfWork.BeginTransactionAsync();
            await unitOfWork.Orders.Add(order);
            await unitOfWork.SaveChangesAsync();

            if (variant == "outbox")
            {
                unitOfWork.Outbox.Add(OrderEvent.From(order, order.Status, OrderChangeReason.PaymentSucceeded));
                await unitOfWork.SaveChangesAsync();
                await unitOfWork.CommitAsync();
            }
            else
            {
                await unitOfWork.CommitAsync();
                var orderEvent = OrderEvent.From(order, order.Status, OrderChangeReason.PaymentSucceeded);
                if (!publishers.TryTake(out var publisher)) throw new InvalidOperationException("Not enough publishers.");
                await publisher.PublishAsync(new MessageEnvelope(Guid.NewGuid(), 0, EventTypes.OrderConfirmed, DateTimeOffset.UtcNow, MessageJson.Serialize(orderEvent)));
                publishers.Add(publisher);
            }

            times[i] = watch.Elapsed.TotalMilliseconds;
        }

        for (var i = 0; i < Warmup; i++) await Book(i);
        total.Start();
        await Parallel.ForEachAsync(Enumerable.Range(Warmup, Measured), new ParallelOptions { MaxDegreeOfParallelism = parallel }, async (i, _) => await Book(i));
        total.Stop();

        var sorted = times.Skip(Warmup).Order().ToArray();
        var row = new { variant, parallel, round, p50 = sorted[Measured / 2], p95 = sorted[(int)(Measured * 0.95)], perSecond = Measured / total.Elapsed.TotalSeconds };
        rows.Add(row);
        Console.WriteLine($"latency {row}");
    }

    foreach (var publisher in publishers) await publisher.DisposeAsync();
    Save("latency", rows);
}

void Save(string name, List<object> rows) =>
    File.WriteAllText(Path.Combine(output, name + ".json"), JsonSerializer.Serialize(rows, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));

internal sealed class SimulatedTime : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UtcNow;
    public void SetUtcNow(DateTimeOffset value) => _now = value;
    public override DateTimeOffset GetUtcNow() => _now;
}
