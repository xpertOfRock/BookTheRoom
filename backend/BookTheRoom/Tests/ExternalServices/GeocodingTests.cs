using System.Net;
using System.Text;
using Application.Exceptions;
using Application.Interfaces;
using Application.Settings;
using Infrastructure.ExternalServices.Geocoding;
using Microsoft.Extensions.DependencyInjection;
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

        private static IOptions<GeocodingSettings> Settings(string provider = GeocodingSettings.OpenStreetMap, string? key = null) =>
            Options.Create(new GeocodingSettings { Provider = provider, GoogleApiKey = key, NominatimUrl = "https://nominatim.test" });

        private static NominatimGeocodingProvider Nominatim(StubHandler handler, IOptions<GeocodingSettings>? options = null) =>
            new(new HttpClient(handler), options ?? Settings(), NullLogger<NominatimGeocodingProvider>.Instance);

        private static GoogleGeocodingProvider Google(StubHandler handler, string? key = "test-key") =>
            new(new HttpClient(handler), Settings(GeocodingSettings.Google, key), NullLogger<GoogleGeocodingProvider>.Instance);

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

        // ---- Google Maps ----

        private const string GoogleSunset = """
            {"status":"OK","results":[{"formatted_address":"8440 Sunset Blvd, West Hollywood, CA 90069, USA",
              "geometry":{"location":{"lat":34.0956,"lng":-118.3761}},
              "address_components":[
                {"long_name":"8440","short_name":"8440","types":["street_number"]},
                {"long_name":"Sunset Boulevard","short_name":"Sunset Blvd","types":["route"]},
                {"long_name":"West Hollywood","short_name":"West Hollywood","types":["locality","political"]},
                {"long_name":"California","short_name":"CA","types":["administrative_area_level_1","political"]},
                {"long_name":"United States","short_name":"US","types":["country","political"]},
                {"long_name":"90069","short_name":"90069","types":["postal_code"]}]}]}
            """;

        [Fact]
        public async Task Google_Reverse_MapsAddressComponents()
        {
            var handler = new StubHandler(_ => Json(GoogleSunset));

            var a = await Google(handler).ReverseAsync(34.0956, -118.3761, CancellationToken.None);

            Assert.Equal("United States", a!.Country);
            Assert.Equal("California", a.State);
            Assert.Equal("West Hollywood", a.City);
            Assert.Equal("8440 Sunset Boulevard", a.Street);
            Assert.Equal("90069", a.PostalCode);
            Assert.Contains("latlng=34.0956,-118.3761", handler.Requests.Single().RequestUri!.Query);
        }

        [Fact]
        public async Task Google_ZeroResults_ReturnsNull()
        {
            var handler = new StubHandler(_ => Json("""{"status":"ZERO_RESULTS","results":[]}"""));

            Assert.Null(await Google(handler).ReverseAsync(0, -30, CancellationToken.None));
        }

        [Fact]
        public async Task Google_RequestDenied_ThrowsGeocodingUnavailable()
        {
            var handler = new StubHandler(_ => Json("""{"status":"REQUEST_DENIED","error_message":"bad key","results":[]}"""));

            await Assert.ThrowsAsync<GeocodingUnavailableException>(
                () => Google(handler).ReverseAsync(1, 1, CancellationToken.None));
        }

        [Fact]
        public async Task Google_WithoutKey_ThrowsWithoutCallingGoogle()
        {
            var handler = new StubHandler(_ => Json(GoogleSunset));

            await Assert.ThrowsAsync<GeocodingUnavailableException>(
                () => Google(handler, key: null).ReverseAsync(1, 1, CancellationToken.None));
            Assert.Empty(handler.Requests);
        }

        // ---- AddressService (provider choice + caching) ----

        private static (AddressService Service, StubHandler Osm, StubHandler GoogleHandler) BuildService(string provider)
        {
            var osm = new StubHandler(_ => Json(NominatimSunset));
            var google = new StubHandler(_ => Json(GoogleSunset));
            var options = Settings(provider, "test-key");

            var services = new ServiceCollection()
                .AddSingleton(Nominatim(osm, options))
                .AddSingleton(new GoogleGeocodingProvider(new HttpClient(google), options, NullLogger<GoogleGeocodingProvider>.Instance))
                .BuildServiceProvider();

            return (new AddressService(services, options, new InMemoryCache()), osm, google);
        }

        [Fact]
        public async Task AddressService_UsesOpenStreetMapByDefault_AndCachesAnswers()
        {
            var (service, osm, google) = BuildService(GeocodingSettings.OpenStreetMap);

            var first = await service.GetAddressAsync(34.0957, -118.376);
            var second = await service.GetAddressAsync(34.0957, -118.376);

            Assert.Equal("West Hollywood", first!.City);
            Assert.Equal(first, second);
            Assert.Single(osm.Requests);
            Assert.Empty(google.Requests);
        }

        [Fact]
        public async Task AddressService_UsesGoogle_WhenConfigured()
        {
            var (service, osm, google) = BuildService("google");

            await service.GetAddressAsync(34.0956, -118.3761);

            Assert.Single(google.Requests);
            Assert.Empty(osm.Requests);
        }

        [Theory]
        [InlineData(91, 0)]
        [InlineData(0, 181)]
        [InlineData(double.NaN, 0)]
        public async Task AddressService_RejectsInvalidCoordinates(double lat, double lng)
        {
            var (service, osm, _) = BuildService(GeocodingSettings.OpenStreetMap);

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.GetAddressAsync(lat, lng));
            Assert.Empty(osm.Requests);
        }

        [Fact]
        public async Task AddressService_Search_IgnoresTooShortQueries()
        {
            var (service, osm, _) = BuildService(GeocodingSettings.OpenStreetMap);

            Assert.Empty(await service.SearchAsync("ab"));
            Assert.Empty(osm.Requests);
        }
    }
}
