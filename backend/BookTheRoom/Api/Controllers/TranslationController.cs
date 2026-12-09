using System.Globalization;
using Application.Translation;

namespace Api.Controllers
{
    /// <summary>
    /// Descriptions of hotels, rooms and apartments in the language of the site (Accept-Language).
    /// The page shows the original at once and replaces it when the translation arrives; 503 means "show the original".
    /// </summary>
    [Route("api/[controller]")]
    [ApiController]
    [AllowAnonymous]
    [EnableRateLimiting("SlidingGet")]
    public class TranslationController(ISender sender) : ControllerBase
    {
        /// <summary>GET api/translation/hotel/5 — the hotel's description. Its name is never translated.</summary>
        [HttpGet("hotel/{id:int}")]
        public Task<PropertyTranslation> Hotel(int id, CancellationToken token) =>
            sender.Send(new GetTranslationQuery(TranslatableKind.Hotel, id, null, Language), token);

        /// <summary>GET api/translation/hotel/5/room/101 — the room's name and description.</summary>
        [HttpGet("hotel/{hotelId:int}/room/{number:int}")]
        public Task<PropertyTranslation> Room(int hotelId, int number, CancellationToken token) =>
            sender.Send(new GetTranslationQuery(TranslatableKind.Room, hotelId, number, Language), token);

        /// <summary>GET api/translation/apartment/7 — the apartment's title and description.</summary>
        [HttpGet("apartment/{id:int}")]
        public Task<PropertyTranslation> Apartment(int id, CancellationToken token) =>
            sender.Send(new GetTranslationQuery(TranslatableKind.Apartment, id, null, Language), token);

        // Set by UseRequestLanguages from Accept-Language; always one of the site's languages.
        private static string Language => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    }
}
