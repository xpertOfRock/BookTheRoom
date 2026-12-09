namespace Api.Contracts.Apartment
{
    public record UpdateApartmentForm
    (
        string Title,
        string Description,
        decimal Price,
        string Country,
        string State,
        string City,
        string Street,
        string PostalCode,
        List<IFormFile>? Images,
        string? Telegram,
        string? Instagram,
        // Sent as repeated "Amenities" fields; none clears the list.
        List<Core.Enums.HotelService>? Amenities = null
    );
}
