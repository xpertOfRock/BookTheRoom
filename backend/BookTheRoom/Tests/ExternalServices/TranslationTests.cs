using System.Net;
using System.Text;
using System.Text.Json;
using Application.Exceptions;
using Application.Settings;
using Application.Translation;
using Application.UseCases.Queries.Room;
using Core.Entities;
using Infrastructure.ExternalServices.Translation;
using MediatR;
using Moq;
using Microsoft.Extensions.Logging.Abstractions;
using Tests.TestDoubles;

namespace Tests.ExternalServices
{
    /// <summary>The translation of descriptions: the cache around the translator and the LibreTranslate client (no network).</summary>
    public class TranslationTests
    {
        private sealed class FakeTranslator(string? detected) : ITextTranslator
        {
            public int Detections { get; private set; }
            public int Translations { get; private set; }
            public bool IsConfigured { get; init; } = true;

            public Task<string?> DetectAsync(string text, CancellationToken token = default)
            {
                Detections++;
                return Task.FromResult(detected);
            }

            public Task<string> TranslateAsync(string text, string from, string to, CancellationToken token = default)
            {
                Translations++;
                return Task.FromResult($"[{from}->{to}] {text}");
            }
        }

        private static TranslationService Service(ITextTranslator translator, InMemoryCache? cache = null) =>
            new(translator, cache ?? new InMemoryCache(), Options.Create(new TranslationSettings { Url = "http://lt", CacheDays = 30 }));

        [Fact]
        public async Task Translation_IsCachedForLong_AndTheTranslatorIsAskedOnce()
        {
            var translator = new FakeTranslator("en");
            var cache = new InMemoryCache();
            var service = Service(translator, cache);

            var first = await service.TranslateAsync("A quiet hotel by the sea.", "uk");
            var second = await service.TranslateAsync("A quiet hotel by the sea.", "uk");

            Assert.Equal("[en->uk] A quiet hotel by the sea.", first.Text);
            Assert.True(first.IsTranslated);
            Assert.Equal(first, second);
            Assert.Equal(1, translator.Translations);
            Assert.Equal(TimeSpan.FromDays(30), Assert.Single(cache.Lifetimes).Value);
        }

        [Fact]
        public async Task EditedText_GetsANewTranslation()
        {
            var translator = new FakeTranslator("en");
            var service = Service(translator);

            await service.TranslateAsync("Old description.", "uk");
            var edited = await service.TranslateAsync("New description.", "uk");

            Assert.Equal("[en->uk] New description.", edited.Text);
            Assert.Equal(2, translator.Translations);
        }

        [Fact]
        public async Task TextInTheRequestedLanguage_IsNotTranslated_ButRemembered()
        {
            var translator = new FakeTranslator("uk");
            var service = Service(translator);

            var result = await service.TranslateAsync("Затишна квартира в центрі.", "uk");
            await service.TranslateAsync("Затишна квартира в центрі.", "uk");

            Assert.False(result.IsTranslated);
            Assert.Equal("Затишна квартира в центрі.", result.Text);
            Assert.Equal(0, translator.Translations);
            Assert.Equal(1, translator.Detections);
        }

        [Fact]
        public async Task EnglishAndUkrainian_AreCachedSeparately()
        {
            var cache = new InMemoryCache();
            var service = Service(new FakeTranslator("en"), cache);

            await service.TranslateAsync("Text.", "uk");
            await service.TranslateAsync("Text.", "en");

            Assert.Equal(2, cache.Lifetimes.Count);
        }

        [Fact]
        public async Task SwitchedOff_IsReported_SoThePageShowsTheOriginal()
        {
            var service = Service(new FakeTranslator("en") { IsConfigured = false });

            await Assert.ThrowsAsync<TranslationUnavailableException>(() => service.TranslateAsync("Text.", "uk"));
        }

        [Fact]
        public async Task OtherLanguages_AreRefused()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => Service(new FakeTranslator("en")).TranslateAsync("Text.", "de"));
        }

        [Theory]
        [InlineData("A king-size bed and a separate living area.", "A large double bed and a separate living area.")]
        [InlineData("King-size bed, flat-screen TV.", "Large double bed, flat-screen TV.")]
        [InlineData("Bedroom 1: 1 king bed", "Bedroom 1: 1 large double bed")]
        [InlineData("A bright room with two queen beds.", "A bright room with two double beds.")]
        [InlineData("1 twin bed  and 1 full bed", "1 single bed  and 1 double bed")]
        [InlineData("2 twin bedsand1 queen bed", "2 single bedsand1 double bed")]
        [InlineData("The air-conditioned suite has 1 bedroom.", "The air-conditioned suite has 1 bedroom.")]
        public void Glossary_RewritesBedSizesTheModelGetsWrong(string text, string expected)
        {
            Assert.Equal(expected, TranslationGlossary.Prepare(text, "en"));
        }

        [Fact]
        public async Task Glossary_IsAppliedBeforeTranslating_AndOnlyToEnglish()
        {
            var service = Service(new FakeTranslator("en"));

            var result = await service.TranslateAsync("One king-size bed.", "uk");

            Assert.Equal("[en->uk] One large double bed.", result.Text);
            Assert.Equal("Ліжко king-size.", TranslationGlossary.Prepare("Ліжко king-size.", "uk"));
        }

        [Fact]
        public void CacheKey_ChangesWithTheGlossaryVersion()
        {
            Assert.StartsWith($"translation:v{TranslationGlossary.Version}:uk:", TranslationService.Key("Text.", "uk"));
        }

        [Theory]
        [InlineData("Presidential Suite", "Президентський люкс")]
        [InlineData("superior twin room ", "Покращений номер із двома ліжками")]
        [InlineData("Borromeo Suite", null)]
        [InlineData(null, null)]
        public void RoomNames_ComeFromTheList_OrStayAsWritten(string? name, string? expected)
        {
            Assert.Equal(expected, RoomNames.Translate(name, "uk"));
            Assert.Null(RoomNames.Translate(name, "en"));
        }

        [Fact]
        public async Task RoomName_IsNotSentToTheTranslator()
        {
            var sender = new Mock<ISender>();
            sender.Setup(s => s.Send(It.IsAny<GetRoomQuery>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Room { HotelId = 1, Number = 101, Name = "Borromeo Suite", Description = "A quiet room." });
            var translator = new FakeTranslator("en");
            var handler = new GetTranslationQueryHandler(sender.Object, Service(translator));

            var result = await handler.Handle(new GetTranslationQuery(TranslatableKind.Room, 1, 101, "uk"), CancellationToken.None);

            Assert.Equal("Borromeo Suite", result.Name);
            Assert.Equal("[en->uk] A quiet room.", result.Description);
            Assert.Equal(1, translator.Translations);
        }

        // ---- LibreTranslate client ----

        private sealed class StubHandler(Func<HttpRequestMessage, string, HttpResponseMessage> respond) : HttpMessageHandler
        {
            public List<(string Path, string Body)> Requests { get; } = new();

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var body = await request.Content!.ReadAsStringAsync(cancellationToken);
                Requests.Add((request.RequestUri!.AbsolutePath, body));
                return respond(request, body);
            }
        }

        private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        private static LibreTranslateClient Client(StubHandler handler) =>
            new(new HttpClient(handler), Options.Create(new TranslationSettings { Url = "http://libretranslate:5000/" }),
                NullLogger<LibreTranslateClient>.Instance);

        [Fact]
        public async Task Client_TakesTheMostConfidentLanguage()
        {
            var handler = new StubHandler((_, _) => Json("""[{"language":"en","confidence":40},{"language":"uk","confidence":92}]"""));

            Assert.Equal("uk", await Client(handler).DetectAsync("Текст"));
            Assert.Equal("/detect", handler.Requests.Single().Path);
        }

        [Fact]
        public async Task Client_TreatsAnUnsureGuessAsUnknown()
        {
            // What LibreTranslate answers for "sfsdf": without the threshold it was "translated" into a random word.
            var handler = new StubHandler((_, _) => Json("""[{"language":"en","confidence":0.0}]"""));

            Assert.Null(await Client(handler).DetectAsync("sfsdf"));
        }

        [Fact]
        public async Task Client_SendsPlainText_FromAndTo()
        {
            var handler = new StubHandler((_, _) => Json("""{"translatedText":"Тихий готель біля моря."}"""));

            var text = await Client(handler).TranslateAsync("A quiet hotel by the sea.", "en", "uk");

            Assert.Equal("Тихий готель біля моря.", text);
            var body = JsonDocument.Parse(handler.Requests.Single().Body).RootElement;
            Assert.Equal("en", body.GetProperty("source").GetString());
            Assert.Equal("uk", body.GetProperty("target").GetString());
            Assert.Equal("text", body.GetProperty("format").GetString()); // Not HTML: descriptions are plain text.
        }

        [Theory]
        [InlineData(HttpStatusCode.BadRequest)]
        [InlineData(HttpStatusCode.InternalServerError)]
        public async Task Client_ReportsErrors_AsUnavailable(HttpStatusCode status)
        {
            var handler = new StubHandler((_, _) => Json("""{"error":"boom"}""", status));

            await Assert.ThrowsAsync<TranslationUnavailableException>(() => Client(handler).TranslateAsync("Text", "en", "uk"));
        }

        [Fact]
        public async Task Client_ReportsAStoppedContainer_AsUnavailable()
        {
            var handler = new StubHandler((_, _) => throw new HttpRequestException("Connection refused"));

            await Assert.ThrowsAsync<TranslationUnavailableException>(() => Client(handler).DetectAsync("Text"));
        }
    }
}
