namespace Api.DTOs
{
    // Price 0 means that the service is included in the room price.
    public record ServiceDTO(string Type, decimal Price, string? Description);
}
