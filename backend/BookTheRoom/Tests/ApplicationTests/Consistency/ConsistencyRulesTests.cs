using Application.Consistency;
using Core.Entities;
using Core.Enums;

namespace Tests.ApplicationTests.Consistency
{
    public class ConsistencyRulesTests
    {
        private static readonly DateTimeOffset Now = new(2035, 5, 1, 12, 0, 0, TimeSpan.Zero);
        private static readonly Guid ReservationId = Guid.NewGuid();

        private static Order NewOrder(OrderStatus status, Guid? reservationId = null) => new()
        {
            Id = 7, HotelId = 1, RoomNumber = 101, Status = status, ChannelReservationId = reservationId,
            CheckIn = Now.AddDays(5), CheckOut = Now.AddDays(7), CreatedAt = Now.AddHours(-1)
        };

        private static PartnerState State(PartnerReservationStatus? reservation = null, bool blocked = false, double minutesAgo = 0) => new(
            "partner1", Now, 1,
            reservation is null ? [] : [new PartnerReservation(ReservationId, 1, 101, new DateOnly(2035, 5, 6), new DateOnly(2035, 5, 8), reservation.Value, Now.AddMinutes(-minutesAgo))],
            blocked ? [new PartnerBlock(7, 1, 101, new DateOnly(2035, 5, 6), new DateOnly(2035, 5, 8))] : []);

        private static DiscrepancyType? Check(PartnerState state, params Order[] orders) =>
            ConsistencyRules.Check(state, orders, Now).SingleOrDefault()?.Type;

        [Theory]
        [InlineData(PartnerReservationStatus.Pending, 0, null)]
        [InlineData(PartnerReservationStatus.Pending, 3, DiscrepancyType.RequestNotAnswered)]
        [InlineData(PartnerReservationStatus.Confirmed, 0, DiscrepancyType.ReservationWithoutOrder)]
        [InlineData(PartnerReservationStatus.Cancelling, 0, DiscrepancyType.ReservationWithoutOrder)]
        [InlineData(PartnerReservationStatus.Cancelled, 0, null)]
        [InlineData(PartnerReservationStatus.Rejected, 0, null)]
        public void ReservationWithoutOrder(PartnerReservationStatus status, double minutesAgo, DiscrepancyType? expected) =>
            Assert.Equal(expected, Check(State(status, minutesAgo: minutesAgo)));

        [Theory]
        [InlineData(PartnerReservationStatus.Pending, OrderStatus.Awaiting, 0, DiscrepancyType.ReservationOutdated)]
        [InlineData(PartnerReservationStatus.Confirmed, OrderStatus.Awaiting, 60, null)]
        [InlineData(PartnerReservationStatus.Confirmed, OrderStatus.Active, 60, null)]
        [InlineData(PartnerReservationStatus.Confirmed, OrderStatus.Closed, 0, DiscrepancyType.ReservationOutdated)]
        [InlineData(PartnerReservationStatus.Cancelling, OrderStatus.Awaiting, 0, null)]
        [InlineData(PartnerReservationStatus.Cancelling, OrderStatus.Awaiting, 3, DiscrepancyType.RequestNotAnswered)]
        [InlineData(PartnerReservationStatus.Cancelling, OrderStatus.Closed, 0, DiscrepancyType.ReservationOutdated)]
        [InlineData(PartnerReservationStatus.Cancelled, OrderStatus.Awaiting, 0, DiscrepancyType.ReservationOutdated)]
        [InlineData(PartnerReservationStatus.Cancelled, OrderStatus.Closed, 0, null)]
        [InlineData(PartnerReservationStatus.Rejected, OrderStatus.Active, 0, DiscrepancyType.ReservationOutdated)]
        public void ReservationAndOrder(PartnerReservationStatus reservation, OrderStatus order, double minutesAgo, DiscrepancyType? expected) =>
            Assert.Equal(expected, Check(State(reservation, minutesAgo: minutesAgo), NewOrder(order, ReservationId)));

        [Theory]
        [InlineData(OrderStatus.Awaiting, true, null)]
        [InlineData(OrderStatus.PendingPayment, true, null)]
        [InlineData(OrderStatus.Awaiting, false, DiscrepancyType.MissingBlock)]
        [InlineData(OrderStatus.PendingPayment, false, DiscrepancyType.MissingBlock)]
        [InlineData(OrderStatus.Closed, true, DiscrepancyType.StaleBlock)]
        [InlineData(OrderStatus.Closed, false, null)]
        public void OrderOfTheSiteAndBlock(OrderStatus order, bool blocked, DiscrepancyType? expected) =>
            Assert.Equal(expected, Check(State(blocked: blocked), NewOrder(order)));

        [Fact]
        public void BlockForUnknownOrder_IsStale() => Assert.Equal(DiscrepancyType.StaleBlock, Check(State(blocked: true)));

        [Fact]
        public void FinishedStay_DoesNotNeedABlock()
        {
            var order = NewOrder(OrderStatus.Active);
            (order.CheckIn, order.CheckOut) = (Now.AddDays(-3), Now.AddHours(-12));

            Assert.Null(Check(State(), order));
        }

        [Theory]
        [InlineData(OrderStatus.Closed, true, DiscrepancyType.PaidButClosed)]
        [InlineData(OrderStatus.Closed, false, null)]
        [InlineData(OrderStatus.Awaiting, true, null)]
        [InlineData(OrderStatus.Awaiting, false, DiscrepancyType.ConfirmedButUnpaid)]
        [InlineData(OrderStatus.PendingPayment, false, null)]
        public void Payments(OrderStatus status, bool isPaid, DiscrepancyType? expected) =>
            Assert.Equal(expected, ConsistencyRules.CheckPayment(NewOrder(status), isPaid)?.Type);

        [Fact]
        public void EveryTypeCanBeHandled_AndAutomaticRepairIsAlwaysAllowedManually()
        {
            foreach (var type in Enum.GetValues<DiscrepancyType>())
            {
                var actions = ConsistencyRules.AllowedActions(type);
                Assert.True(actions.Length > 1, type.ToString());
                Assert.Contains(DiscrepancyAction.Ignore, actions);
                if (ConsistencyRules.AutomaticRepair(type) is DiscrepancyAction repair) Assert.Contains(repair, actions);
            }
        }

        [Fact]
        public void MoneyAndCancellations_AreNeverAutomatic() =>
            Assert.DoesNotContain(Enum.GetValues<DiscrepancyType>().Select(ConsistencyRules.AutomaticRepair),
                a => a is DiscrepancyAction.RefundPayment or DiscrepancyAction.CloseOrder or DiscrepancyAction.RejectReservation);
    }
}
