namespace Application.Caching
{
    // Single place for cache key formats so that readers and invalidators always agree.
    public static class CacheKeys
    {
        public static string Hotel(int id) => $"hotel-{id}";
        public const string HotelCountries = "hotel-countries";
        public static string Room(int hotelId, int number) => $"hotel-{hotelId}-room-{number}";
        public static string Apartment(int id) => $"apartment-{id}";
        public static string Chat(Guid id) => $"chat-{id}";
    }
}
