using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace PartnerChannel
{
    public sealed record CreateReservation(int HotelId, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut, string? GuestName);

    public enum Outcome { Ok, Invalid, NotFound, Conflict }

    public sealed record Result(Outcome Outcome, string? Error = null, Reservation? Reservation = null);

    /// <summary>
    /// Sells rooms by the local copy of the occupancy. The copy may lag behind, so a sale is only a Pending
    /// reservation until BookTheRoom confirms it; a lost race ends as Rejected, never as a double booking.
    /// </summary>
    public class ReservationService(ChannelDbContext context, TimeProvider time, IOptions<PartnerSettings> partner)
    {
        private readonly string _partner = partner.Value.Name;

        public IQueryable<ChannelRoom> FreeRooms(DateOnly checkIn, DateOnly checkOut) => context.Rooms
            .Where(r => r.IsActive)
            .Where(r => !context.Blocks.Any(b =>
                b.HotelId == r.HotelId && b.RoomNumber == r.Number && !b.IsReleased &&
                b.CheckIn < checkOut && b.CheckOut > checkIn))
            .Where(r => !context.Reservations.Any(x =>
                x.HotelId == r.HotelId && x.RoomNumber == r.Number && Reservation.HoldingRoom.Contains(x.Status) &&
                x.CheckIn < checkOut && x.CheckOut > checkIn));

        public async Task<Result> CreateAsync(CreateReservation request, CancellationToken token = default)
        {
            var guestName = request.GuestName?.Trim();

            if (string.IsNullOrEmpty(guestName) || guestName.Length > 100)
                return new Result(Outcome.Invalid, "Enter the guest's name (up to 100 characters).");

            if (request.CheckIn < DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime) || request.CheckOut <= request.CheckIn)
                return new Result(Outcome.Invalid, "Check the dates: check-in can't be in the past and check-out must be later.");

            var room = await FreeRooms(request.CheckIn, request.CheckOut)
                .FirstOrDefaultAsync(r => r.HotelId == request.HotelId && r.Number == request.RoomNumber, token);

            if (room is null) return new Result(Outcome.Conflict, "The room is not available for these dates.");

            var reservation = new Reservation
            {
                Id = Guid.NewGuid(),
                HotelId = room.HotelId,
                RoomNumber = room.Number,
                GuestName = guestName,
                CheckIn = request.CheckIn,
                CheckOut = request.CheckOut,
                Price = room.Price * (request.CheckOut.DayNumber - request.CheckIn.DayNumber),
                Status = ReservationStatus.Pending,
                CreatedAt = time.GetUtcNow(),
                UpdatedAt = time.GetUtcNow()
            };

            context.Reservations.Add(reservation);
            context.AddToOutbox(EventTypes.ChannelReservationRequested, new ReservationRequested(
                _partner, reservation.Id, room.HotelId, room.Number, request.CheckIn, request.CheckOut, guestName));

            try
            {
                // One SaveChanges = one transaction: the reservation and the request to BookTheRoom.
                await context.SaveChangesAsync(token);
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                return new Result(Outcome.Conflict, "The room has just been booked by another guest.");
            }

            return new Result(Outcome.Ok, Reservation: reservation);
        }

        // Parallel inserts that violate the exclusion constraint may also end as a deadlock, which EF wraps once more.
        private static bool IsConflict(Exception? ex)
        {
            for (; ex is not null; ex = ex.InnerException)
                if (ex is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.DeadlockDetected }) return true;

            return false;
        }

        public async Task<Result> CancelAsync(Guid id, CancellationToken token = default)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(token);

            // Only Confirmed: a Pending reservation may have no order in BookTheRoom yet, so there would be nothing to cancel.
            var changed = await context.Reservations
                .Where(r => r.Id == id && r.Status == ReservationStatus.Confirmed)
                .ExecuteUpdateAsync(e => e
                    .SetProperty(r => r.Status, ReservationStatus.Cancelling)
                    .SetProperty(r => r.UpdatedAt, time.GetUtcNow()), token);

            if (changed == 0)
            {
                return await context.Reservations.AnyAsync(r => r.Id == id, token)
                    ? new Result(Outcome.Conflict, "Only a confirmed reservation can be cancelled.")
                    : new Result(Outcome.NotFound, "There is no such reservation.");
            }

            context.AddToOutbox(EventTypes.ChannelReservationCancelled, new ReservationCancelled(_partner, id));
            await context.SaveChangesAsync(token);
            await transaction.CommitAsync(token);

            return new Result(Outcome.Ok, Reservation: await context.Reservations.AsNoTracking().SingleAsync(r => r.Id == id, token));
        }

        public async Task RequestSyncAsync(CancellationToken token = default)
        {
            context.AddToOutbox(EventTypes.ChannelSyncRequested, new SyncRequested(_partner, time.GetUtcNow()));
            await context.SaveChangesAsync(token);
        }
    }
}
