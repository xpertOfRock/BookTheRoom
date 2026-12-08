namespace Application.Assistant
{
    public sealed record RoomSearch(
        DateOnly CheckIn, DateOnly CheckOut, string? Place, decimal? MaxPricePerNight, int? MinStars, RoomCategory? Category, IReadOnlyList<HotelService> Services, bool CheapestFirst);

    public sealed record RoomOffer(
        int HotelId, string HotelName, string Country, string City, int Stars, double? GuestScore, IReadOnlyList<string> Services,
        int RoomNumber, string RoomName, RoomCategory Category, decimal PricePerNight, int Nights, decimal Total, string? Image, string HotelDescription);

    public sealed record HotelInfo(
        int Id, string Name, string Address, int Stars, double? GuestScore, int Reviews, IReadOnlyList<ServiceInfo> Services, string Description, int Rooms, decimal? MinPrice, decimal? MaxPrice);

    // Price 0: included in the room price.
    public sealed record ServiceInfo(string Type, decimal Price, string? Description);

    public sealed record GuestBooking(int OrderId, string HotelName, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut, decimal Price, OrderStatus Status);

    /// <summary>Read-only data for the chat. Nothing here can change a booking.</summary>
    public interface IAssistantData
    {
        /// <summary>Free rooms, at most two per hotel, and the number of all matching rooms.</summary>
        Task<(List<RoomOffer> Rooms, int Total)> SearchAsync(RoomSearch search, int limit, CancellationToken token = default);

        /// <summary>Null if there is no such room or it is not free.</summary>
        Task<RoomOffer?> GetFreeRoomAsync(int hotelId, int roomNumber, DateOnly checkIn, DateOnly checkOut, CancellationToken token = default);

        Task<HotelInfo?> GetHotelAsync(int hotelId, CancellationToken token = default);

        Task<List<GuestBooking>> GetBookingsAsync(string userId, CancellationToken token = default);
    }
}
