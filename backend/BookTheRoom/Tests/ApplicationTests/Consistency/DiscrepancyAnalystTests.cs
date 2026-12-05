using System.Text.Json;
using Application.Ai;
using Application.Consistency;
using Application.Exceptions;
using Core.Enums;

namespace Tests.ApplicationTests.Consistency
{
    public class DiscrepancyAnalystTests
    {
        private readonly Mock<IAiClient> _ai = new();
        private AiRequest? _request;

        private static readonly DiscrepancyEvidence Evidence = new(
            DiscrepancyType.ReservationWithoutOrder, "Sold, but no order.", "No such order", "Reservation is Confirmed", "partner1",
            TimeSpan.FromMinutes(5), 0, null, "order No. 9, Awaiting, made by the site",
            [new EvidenceEvent("order.confirmed", "status Awaiting, reason ChannelBooking", TimeSpan.FromHours(3), TimeSpan.FromHours(3)),
             new EvidenceEvent("order.closed", "status Closed, reason Manual", TimeSpan.FromSeconds(30), null)],
            TimeSpan.FromSeconds(20), ["booktheroom.channel-requests: channel.reservation.cancelled, error: boom"]);

        private Task<AnalystOpinion> Analyse(string answer)
        {
            _ai.Setup(a => a.AskAsync(It.IsAny<AiRequest>(), It.IsAny<CancellationToken>()))
               .Callback<AiRequest, CancellationToken>((r, _) => _request = r)
               .ReturnsAsync(new AiAnswer(answer, "claude-opus-5-5", 0.01m));
            return new DiscrepancyAnalyst(_ai.Object).AnalyseAsync(Evidence);
        }

        private static string Json(string action, string cause = "OrderDeleted") => JsonSerializer.Serialize(new
        {
            explanation = "The order was deleted.", cause, consequences = "The guest keeps the room.", action, confidence = "High"
        });

        [Fact]
        public async Task Opinion_IsParsed()
        {
            var opinion = await Analyse(Json("RejectReservation"));

            Assert.Equal((DiscrepancyCause.OrderDeleted, DiscrepancyAction.RejectReservation, AnalysisConfidence.High), (opinion.Cause, opinion.Action, opinion.Confidence));
            Assert.Equal("The order was deleted.", opinion.Explanation);
        }

        [Fact]
        public async Task Model_CanChooseOnlyFromAllowedActions()
        {
            await Analyse(Json("RejectReservation"));

            var actions = _request!.OutputSchema!.Value.GetProperty("properties").GetProperty("action").GetProperty("enum").EnumerateArray().Select(a => a.GetString());
            Assert.Equal(["AskPartnerToRepeat", "RejectReservation", "Ignore"], actions);
        }

        [Theory]
        [InlineData("RefundPayment")] // Exists, but not for this type.
        [InlineData("DeleteEverything")]
        public async Task ForbiddenAction_IsRefused_EvenIfTheModelReturnsIt(string action) =>
            await Assert.ThrowsAsync<AiUnavailableException>(() => Analyse(Json(action)));

        [Theory]
        [InlineData("not json")]
        [InlineData("{}")]
        [InlineData("[]")]
        public async Task BrokenAnswer_IsRefused(string answer) => await Assert.ThrowsAsync<AiUnavailableException>(() => Analyse(answer));

        [Fact]
        public async Task Question_ContainsTheEvidence()
        {
            await Analyse(Json("Ignore"));

            var question = _request!.Messages.Single().Text;
            Assert.Contains("order No. 9, Awaiting, made by the site", question);
            Assert.Contains("order.closed (status Closed, reason Manual), created 30 seconds ago, NOT SENT YET", question);
            Assert.Contains("error: boom", question);
            Assert.Contains("Last report of partner1: 20 seconds ago", question);
        }
    }
}
