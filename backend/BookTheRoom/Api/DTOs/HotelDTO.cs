using Core.Entities;

namespace Api.DTOs
{
    public record HotelDTO
    (
        int Id,
        string Name,
        string Description,
        string Address,
        string JsonAddress,
        int Rating,      
        float? UserScore,
        List<string>? Images,
        List<Comment>? Comments,
        List<ServiceDTO> Services,
        double? Latitude = null,
        double? Longitude = null
    );
}