using Core.Entities;
using Core.Enums;

namespace Core.Contracts
{
    /// <summary>A facility as it is entered by the administrator and shown to guests.</summary>
    public record HotelServiceItem(HotelService Type, decimal Price = 0, string? Description = null)
    {
        /// <summary>One entity per type: if a type is repeated, the last entry wins.</summary>
        public static List<Service> ToEntities(int hotelId, IEnumerable<HotelServiceItem>? items) =>
            (items ?? [])
                .GroupBy(i => i.Type)
                .Select(g => g.Last())
                .Select(i => new Service
                {
                    HotelId = hotelId,
                    Type = i.Type,
                    Price = i.Price,
                    Description = string.IsNullOrWhiteSpace(i.Description) ? null : i.Description.Trim()
                })
                .ToList();
    }
}
