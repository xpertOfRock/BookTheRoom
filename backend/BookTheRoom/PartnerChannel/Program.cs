using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using PartnerChannel;
using Shared.Messaging.RabbitMq;

// Imitation of an external sales channel (an online travel agency) that sells rooms of BookTheRoom.
// A separate service with its own database; it talks to BookTheRoom only by events.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ChannelDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Database")));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<ReservationService>();
builder.Services.AddMessaging<ChannelDbContext>();
builder.Services.AddMessageConsumer<ChannelDbContext, InboundHandler>(RabbitMqTopology.PartnerChannel);
builder.Services.AddHostedService<SyncBackgroundService>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<ChannelDbContext>().Database.MigrateAsync();

app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

api.MapGet("/rooms", async (DateOnly checkIn, DateOnly checkOut, ReservationService service, CancellationToken token) =>
    checkOut <= checkIn
        ? Results.BadRequest(new { error = "Check-out must be after check-in." })
        : Results.Ok(await service.FreeRooms(checkIn, checkOut).AsNoTracking()
            .OrderBy(r => r.HotelName).ThenBy(r => r.Number).ToListAsync(token)));

api.MapGet("/reservations", async (ChannelDbContext context, CancellationToken token) => Results.Ok(await (
    from reservation in context.Reservations
    join room in context.Rooms on new { reservation.HotelId, Number = reservation.RoomNumber } equals new { room.HotelId, room.Number }
    orderby reservation.CreatedAt descending
    select new
    {
        reservation.Id, reservation.GuestName, room.HotelName, reservation.RoomNumber, reservation.CheckIn, reservation.CheckOut,
        reservation.Price, reservation.Status, reservation.RejectionReason, reservation.OrderId
    }).Take(50).ToListAsync(token)));

api.MapPost("/reservations", async (CreateReservation request, ReservationService service, CancellationToken token) =>
    ToHttp(await service.CreateAsync(request, token)));

api.MapPost("/reservations/{id:guid}/cancel", async (Guid id, ReservationService service, CancellationToken token) =>
    ToHttp(await service.CancelAsync(id, token)));

api.MapGet("/sync", async (ChannelDbContext context, CancellationToken token) =>
    Results.Ok(await context.SyncStates.AsNoTracking().SingleAsync(token)));

api.MapPost("/sync", async (ReservationService service, CancellationToken token) =>
{
    await service.RequestSyncAsync(token);
    return Results.Accepted();
});

app.Run();

// 202: the sale is recorded here, the final answer of BookTheRoom comes later.
static IResult ToHttp(Result result) => result.Outcome switch
{
    Outcome.Ok => Results.Accepted(value: result.Reservation),
    Outcome.NotFound => Results.NotFound(new { error = result.Error }),
    Outcome.Conflict => Results.Conflict(new { error = result.Error }),
    _ => Results.BadRequest(new { error = result.Error })
};
