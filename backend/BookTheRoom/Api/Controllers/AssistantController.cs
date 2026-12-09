using System.Globalization;
using Application.Ai;
using Application.Assistant;

namespace Api.Controllers
{
    public sealed record ChatMessageForm(string Role, string Text);

    public sealed record ChatForm(List<ChatMessageForm> Messages);

    /// <summary>The chat with the AI assistant. Open to visitors; the daily budget and the rate limit protect the money.</summary>
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class AssistantController(IAssistantService assistant) : ControllerBase
    {
        private const int MaxMessages = 16;
        private const int MaxQuestionLength = 1000;
        private const int MaxAnswerLength = 4000;

        // The site's languages; the request culture comes from Accept-Language (see UseRequestLanguages).
        private static readonly Dictionary<string, (string NoQuestion, string TooLong)> Errors = new()
        {
            ["en"] = ("Write a question first.", "A message can't be longer than {0} characters."),
            ["uk"] = ("Спочатку напишіть запитання.", "Повідомлення не може бути довшим за {0} символів."),
        };

        [HttpGet]
        public IActionResult Get() => Ok(new { assistant.IsAvailable });

        /// <summary>The browser keeps the conversation and sends it every time: nothing is stored on the server.</summary>
        [HttpPost]
        [EnableRateLimiting("Assistant")]
        public async Task<IActionResult> Post([FromBody] ChatForm form, CancellationToken token)
        {
            // A token that was sent but is not valid usually has expired: 401 makes the site refresh it and repeat.
            if (User.Identity?.IsAuthenticated != true && Request.Headers.ContainsKey("Authorization")) return Unauthorized();

            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var errors = Errors.GetValueOrDefault(language, Errors["en"]);

            var history = (form.Messages ?? []).TakeLast(MaxMessages)
                .Where(m => !string.IsNullOrWhiteSpace(m.Text))
                // The conversation must start with the guest.
                .SkipWhile(m => m.Role != "user")
                .Select(m => new AiMessage(m.Role == "user", m.Text.Trim()))
                .ToList();

            if (history.Count == 0 || !history[^1].IsUser) return BadRequest(new { message = errors.NoQuestion });

            if (history.Any(m => m.Text.Length > (m.IsUser ? MaxQuestionLength : MaxAnswerLength)))
                return BadRequest(new { message = string.Format(errors.TooLong, MaxQuestionLength) });

            var userId = User.Identity?.IsAuthenticated == true ? User.GetUserId() : null;
            var reply = await assistant.ReplyAsync(history, userId, language, token);

            return Ok(new
            {
                reply.Text,
                rooms = reply.Rooms.Select(c => new
                {
                    c.Offer.HotelId, c.Offer.HotelName, c.Offer.City, c.Offer.Country, c.Offer.Stars, c.Offer.GuestScore,
                    c.Offer.RoomNumber, c.Offer.RoomName, c.Offer.PricePerNight, c.Offer.Nights, c.Offer.Total, c.Offer.Image,
                    c.CheckIn, c.CheckOut, c.Reason
                })
            });
        }
    }
}
