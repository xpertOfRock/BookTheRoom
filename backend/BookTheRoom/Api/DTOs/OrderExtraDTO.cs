namespace Api.DTOs
{
    // A paid facility added to a booking and what was paid for it for the whole stay.
    public record OrderExtraDTO(string Type, decimal Price);
}
