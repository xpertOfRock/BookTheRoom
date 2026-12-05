using Application.Consistency;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using PartnerChannel;

namespace Experiments
{
    /// <param name="Confirmed">Bookings that some guest believes to be confirmed.</param>
    /// <param name="DoubleBookings">Pairs of such bookings of one room with common nights.</param>
    /// <param name="Discrepancies">Differences between the site and the partners, by the rules of the monitor.</param>
    /// <param name="DuplicateOrders">Extra orders created on the site for the same reservation.</param>
    public sealed record State(int Confirmed, int DoubleBookings, int Discrepancies, int DuplicateOrders);

    public static class Measurement
    {
        private sealed record Booking(int Room, DateOnly CheckIn, DateOnly CheckOut);

        /// <summary>Looks at all three databases from outside, the same way for every variant.</summary>
        public static async Task<State> TakeAsync(Stores stores, DateTimeOffset now)
        {
            await using var main = stores.Main();
            var orders = await main.Orders.AsNoTracking().OrderBy(o => o.Id).ToListAsync();

            // A booking of a partner's guest is counted where the guest made it, not twice.
            var bookings = orders.Where(o => o.ChannelReservationId is null && OrderStatuses.HoldingRoom.Contains(o.Status))
                .Select(o => new Booking(o.RoomNumber, Days.Of(o.CheckIn), Days.Of(o.CheckOut))).ToList();

            var unique = orders.Where(o => o.ChannelReservationId is null)
                .Concat(orders.Where(o => o.ChannelReservationId is not null).GroupBy(o => o.ChannelReservationId).Select(g => g.First())).ToList();

            var discrepancies = 0;

            foreach (var name in Stores.Partners)
            {
                await using var partner = stores.Partner(name);
                var reservations = await partner.Reservations.AsNoTracking().ToListAsync();
                var blocks = await partner.Blocks.AsNoTracking().Where(b => !b.IsReleased).ToListAsync();

                bookings.AddRange(reservations.Where(r => r.Status is ReservationStatus.Confirmed or ReservationStatus.Cancelling)
                    .Select(r => new Booking(r.RoomNumber, r.CheckIn, r.CheckOut)));

                var state = new PartnerState(name, now, 0,
                    reservations.Select(r => new PartnerReservation(r.Id, r.HotelId, r.RoomNumber, r.CheckIn, r.CheckOut,
                        Enum.Parse<PartnerReservationStatus>(r.Status.ToString()), r.UpdatedAt)).ToList(),
                    blocks.Select(b => new PartnerBlock(b.OrderId, b.HotelId, b.RoomNumber, b.CheckIn, b.CheckOut)).ToList());

                // Everything has been delivered, so whatever is still pending will stay so.
                discrepancies += ConsistencyRules.Check(state, unique, now + TimeSpan.FromHours(1)).Count;
            }

            var pairs = bookings.GroupBy(b => b.Room).Sum(room =>
            {
                var list = room.ToList();
                return Enumerable.Range(0, list.Count).Sum(i => list.Skip(i + 1).Count(b => b.CheckIn < list[i].CheckOut && b.CheckOut > list[i].CheckIn));
            });

            return new State(bookings.Count, pairs, discrepancies, orders.Count - unique.Count);
        }
    }
}
