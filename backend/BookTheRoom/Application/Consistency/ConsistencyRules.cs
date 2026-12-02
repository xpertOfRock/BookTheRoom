namespace Application.Consistency
{
    public sealed record Finding(
        DiscrepancyType Type, string Key, int? OrderId, Guid? ReservationId,
        int HotelId, int RoomNumber, DateTimeOffset CheckIn, DateTimeOffset CheckOut,
        string Description, string SiteState, string OtherState);

    /// <summary>
    /// The invariants of the distributed system and what may be done when they are broken.
    /// Pure functions: no database, no clock, no network.
    /// </summary>
    public static class ConsistencyRules
    {
        /// <summary>An answer normally takes a couple of seconds; with one retry about half a minute.</summary>
        public static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(2);

        /// <summary>The repair that is always safe, so it needs no human. Null if a human has to decide.</summary>
        public static DiscrepancyAction? AutomaticRepair(DiscrepancyType type) => type switch
        {
            // Both only repeat a message; its receiver ignores it if it has been processed already.
            DiscrepancyType.ReservationOutdated or DiscrepancyType.StaleBlock or DiscrepancyType.MissingBlock
                => DiscrepancyAction.ResendOrderState,
            DiscrepancyType.RequestNotAnswered => DiscrepancyAction.AskPartnerToRepeat,
            _ => null
        };

        public static DiscrepancyAction[] AllowedActions(DiscrepancyType type) => type switch
        {
            DiscrepancyType.ReservationWithoutOrder or DiscrepancyType.RequestNotAnswered
                => [DiscrepancyAction.AskPartnerToRepeat, DiscrepancyAction.RejectReservation, DiscrepancyAction.Ignore],
            DiscrepancyType.ReservationOutdated or DiscrepancyType.StaleBlock or DiscrepancyType.MissingBlock
                => [DiscrepancyAction.ResendOrderState, DiscrepancyAction.Ignore],
            DiscrepancyType.PaidButClosed => [DiscrepancyAction.RefundPayment, DiscrepancyAction.Ignore],
            DiscrepancyType.ConfirmedButUnpaid => [DiscrepancyAction.CloseOrder, DiscrepancyAction.Ignore],
            _ => [DiscrepancyAction.Ignore]
        };

        /// <param name="orders">Orders that occupy a room now or later, plus every order the partner mentions.</param>
        public static List<Finding> Check(PartnerState state, IReadOnlyCollection<Order> orders, DateTimeOffset now)
        {
            var findings = new List<Finding>();
            var byId = orders.ToDictionary(o => o.Id);
            var byReservation = orders.Where(o => o.ChannelReservationId is not null).ToDictionary(o => o.ChannelReservationId!.Value);

            foreach (var reservation in state.Reservations)
            {
                var order = byReservation.GetValueOrDefault(reservation.Id);

                if (Compare(reservation, order, now) is var (type, description))
                    findings.Add(new Finding(type, $"{state.Partner}:reservation:{reservation.Id}", order?.Id, reservation.Id,
                        reservation.HotelId, reservation.RoomNumber, Midnight(reservation.CheckIn), Midnight(reservation.CheckOut),
                        description, Describe(order), $"Reservation is {reservation.Status}"));
            }

            foreach (var block in state.Blocks)
            {
                var order = byId.GetValueOrDefault(block.OrderId);
                if (order is not null && HoldsRoom(order)) continue;

                findings.Add(new Finding(DiscrepancyType.StaleBlock, $"{state.Partner}:order:{block.OrderId}", block.OrderId, null,
                    block.HotelId, block.RoomNumber, Midnight(block.CheckIn), Midnight(block.CheckOut),
                    "The room is free, but the partner doesn't sell it.", Describe(order), "Room is occupied"));
            }

            var own = state.Reservations.Select(r => r.Id).ToHashSet();
            var blocked = state.Blocks.Select(b => b.OrderId).ToHashSet();

            foreach (var order in orders.Where(o => HoldsRoom(o) && o.CheckOut > now))
            {
                var knownAsReservation = order.ChannelReservationId is Guid id && own.Contains(id);
                if (knownAsReservation || blocked.Contains(order.Id)) continue;

                findings.Add(new Finding(DiscrepancyType.MissingBlock, $"{state.Partner}:order:{order.Id}", order.Id, null,
                    order.HotelId, order.RoomNumber, order.CheckIn, order.CheckOut,
                    "The room is occupied, but the partner can still offer it to guests.", Describe(order), "Room is free"));
            }

            return findings;
        }

        private static (DiscrepancyType, string)? Compare(PartnerReservation reservation, Order? order, DateTimeOffset now)
        {
            var isOverdue = now - reservation.UpdatedAt > AnswerTimeout;

            if (order is null)
            {
                return reservation.Status switch
                {
                    PartnerReservationStatus.Pending => isOverdue
                        ? (DiscrepancyType.RequestNotAnswered, "The partner's guest has been waiting for a confirmation for too long.")
                        : null,
                    PartnerReservationStatus.Cancelled or PartnerReservationStatus.Rejected => null,
                    _ => (DiscrepancyType.ReservationWithoutOrder, "The partner has sold the room, but there is no order for it on the site.")
                };
            }

            var holds = HoldsRoom(order);

            return reservation.Status switch
            {
                PartnerReservationStatus.Pending => (DiscrepancyType.ReservationOutdated, "The request was processed, but the partner has not received the answer."),
                PartnerReservationStatus.Confirmed when !holds => (DiscrepancyType.ReservationOutdated, "The order is closed, but the partner still shows the reservation as confirmed."),
                PartnerReservationStatus.Cancelling when !holds => (DiscrepancyType.ReservationOutdated, "The order is closed, but the partner is still waiting for the cancellation."),
                PartnerReservationStatus.Cancelling when isOverdue => (DiscrepancyType.RequestNotAnswered, "The guest cancelled the reservation, but the order is still active."),
                PartnerReservationStatus.Cancelled or PartnerReservationStatus.Rejected or PartnerReservationStatus.Completed when holds
                    => (DiscrepancyType.ReservationOutdated, "The order is active, but the partner considers the reservation finished."),
                _ => null
            };
        }

        public static Finding? CheckPayment(Order order, bool isPaid)
        {
            (DiscrepancyType Type, string Description)? problem = (order.Status, isPaid) switch
            {
                (OrderStatus.Closed, true) => (DiscrepancyType.PaidButClosed, "The guest's card was charged, but the order is closed."),
                (OrderStatus.Awaiting or OrderStatus.Active, false) => (DiscrepancyType.ConfirmedButUnpaid, "The order is confirmed, but there is no payment for it."),
                _ => null
            };

            return problem is null ? null : new Finding(problem.Value.Type, PaymentKey(order.Id), order.Id, null,
                order.HotelId, order.RoomNumber, order.CheckIn, order.CheckOut,
                problem.Value.Description, Describe(order), isPaid ? "Payment is successful" : "No successful payment");
        }

        public static string PaymentKey(int orderId) => $"payment:{orderId}";

        private static bool HoldsRoom(Order order) => OrderStatuses.HoldingRoom.Contains(order.Status);

        private static string Describe(Order? order) => order is null ? "No such order" : $"Order {order.Id} is {order.Status}";

        private static DateTimeOffset Midnight(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
    }
}
