using System.Net;
using System.Text;
using Application.Exceptions;
using Application.Interfaces;
using Application.Settings;
using Infrastructure.ExternalServices.Geocoding;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests.ExternalServices
{
    // Geocoding providers are tested against canned provider responses (no network).
    public class GeocodingTests
    {
        private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            public List<HttpRequestMessage> Requests { get; } = new();

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Requests.Add(request);
                return Task.FromResult(respond(request));
            }
        }

        private sealed class InMemoryCache : ICacheService
        {
            private readonly Dictionary<string, object> _items = new();
            public Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class =>
                Task.FromResult(_items.TryGetValue(key, out var v) ? (T?)v : null);
            public Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class
            {
                _items[key] = value;
                return Task.CompletedTask;
            }
            public Task RemoveAsync(string key, CancellationToken token = default)
            {
                _items.Remove(key);
                return Task.CompletedTask;
            }
        }

        private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        private static readonly IOptions<GeocodingSettings> Settings =
            Options.Create(new GeocodingSettings { NominatimUrl = "https://nominatim.test" });

        private static NominatimGeocodingProvider Nominatim(StubHandler handler) =>
            new(new HttpClient(handler), Settings, NullLogger<NominatimGeocodingProvider>.Instance);

        private const string NominatimSunset = """
            {"lat":"34.0957","lon":"-118.3760","display_name":"8440, Sunset Boulevard, West Hollywood, California, 90069, United States",
             "address":{"house_number":"8440","road":"Sunset Boulevard","city":"West Hollywood","county":"Los Angeles County",
                        "state":"California","postcode":"90069","country":"United States","country_code":"us"}}
            """;

        // ---- OpenStreetMap / Nominatim ----

        [Fact]
        public async Task Nominatim_Reverse_MapsAddressParts_HouseNumberFirstInUs()
        {
            var handler = new StubHandler(_ => Json(NominatimSunset));

            var a = await Nominatim(handler).ReverseAsync(34.0957, -118.376, CancellationToken.None);

            Assert.NotNull(a);
            Assert.Equal(34.0957, a!.Latitude);
            Assert.Equal(-118.376, a.Longitude);
            Assert.Equal("United States", a.Country);
            Assert.Equal("California", a.State);
            Assert.Equal("West Hollywood", a.City);
            Assert.Equal("8440 Sunset Boulevard", a.Street);
            Assert.Equal("90069", a.PostalCode);
        }

        [Fact]
        public async Task Nominatim_Reverse_EuropeanAddress_StreetBeforeNumber_TownAsCity()
        {
            var handler = new StubHandler(_ => Json("""
                {"lat":"56.4446","lon":"9.4024","display_name":"Golf Hotel Viborg",
                 "address":{"house_number":"275","road":"Randersvej","town":"Viborg","state":"Central Denmark Region",
                            "postcode":"8800","country":"Denmark","country_code":"dk"}}
                """));

            var a = await Nominatim(handler).ReverseAsync(56.4446, 9.4024, CancellationToken.None);

            Assert.Equal("Randersvej 275", a!.Street);
            Assert.Equal("Viborg", a.City);
            Assert.Equal("Central Denmark Region", a.State);
        }

        [Fact]
        public async Task Nominatim_Reverse_SendsInvariantCoordinatesAndUserAgent()
        {
            var handler = new StubHandler(_ => Json(NominatimSunset));

            await Nominatim(handler).ReverseAsync(34.5, -118.25, CancellationToken.None);

            var request = handler.Requests.Single();
            Assert.Contains("lat=34.5", request.RequestUri!.Query);
            Assert.Contains("lon=-118.25", request.RequestUri.Query);
            Assert.Contains("accept-language=en", request.RequestUri.Query);
            Assert.NotEmpty(request.Headers.UserAgent);
        }

        [Fact]
        public async Task Nominatim_Reverse_ReturnsNull_WhenNothingIsThere()
        {
            var handler = new StubHandler(_ => Json("""{"error":"Unable to geocode"}"""));

            Assert.Null(await Nominatim(handler).ReverseAsync(0, -30, CancellationToken.None));
        }

        [Fact]
        public async Task Nominatim_Throws_GeocodingUnavailable_WhenRateLimited()
        {
            var handler = new StubHandler(_ => Json("", HttpStatusCode.TooManyRequests));

            await Assert.ThrowsAsync<GeocodingUnavailableException>(
                () => Nominatim(handler).ReverseAsync(1, 1, CancellationToken.None));
        }

        [Fact]
        public async Task Nominatim_Search_ReturnsAllMatches()
        {
            var handler = new StubHandler(_ => Json($"[{NominatimSunset},{NominatimSunset}]"));

            var results = await Nominatim(handler).SearchAsync("8440 Sunset", 5, CancellationToken.None);

            Assert.Equal(2, results.Count);
            Assert.Contains("q=8440%20Sunset", handler.Requests.Single().RequestUri!.AbsoluteUri);
        }

        // ---- AddressService (validation + caching) ----

        private static (AddressService Service, StubHandler Osm) BuildService()
        {
            var osm = new StubHandler(_ => Json(NominatimSunset));
            return (new AddressService(Nominatim(osm), Settings, new InMemoryCache()), osm);
        }

        [Fact]
        public async Task AddressService_CachesAnswers()
        {
            var (service, osm) = BuildService();

            var first = await service.GetAddressAsync(34.0957, -118.376);
            var second = await service.GetAddressAsync(34.0957, -118.376);

            Assert.Equal("West Hollywood", first!.City);
            Assert.Equal(first, second);
            Assert.Single(osm.Requests);
        }

        [Theory]
        [InlineData(91, 0)]
        [InlineData(0, 181)]
        [InlineData(double.NaN, 0)]
        public async Task AddressService_RejectsInvalidCoordinates(double lat, double lng)
        {
            var (service, osm) = BuildService();

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAddressAsync(lat, lng));
            Assert.Empty(osm.Requests);
        }

        [Fact]
        public async Task AddressService_Search_IgnoresTooShortQueries()
        {
            var (service, osm) = BuildService();

            Assert.Empty(await service.SearchAsync("ab"));
            Assert.Empty(osm.Requests);
        }
    }
}
