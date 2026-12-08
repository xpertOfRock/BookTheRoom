namespace Api.Contracts.Hotel
{
    public record UpdateHotelForm
    (
        string Name,
        string Description,
        int Rating,
        // JSON array of services, e.g. [{"type":"Pool","price":0}]; a multipart form has no better way to send a list of objects.
        string? Services,
        string? Country,
        string? State,
        string? City,
        string? Street,
        string? PostalCode,
        List<IFormFile>? Images,
        double? Latitude = null,
        double? Longitude = null
    );
}