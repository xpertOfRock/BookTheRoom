using Core.Interfaces;
using Core.Enums;

namespace Core.Entities
{
    /// <summary>A facility or an extra option of a hotel. A hotel has each type at most once.</summary>
    public class Service : IEntity
    {
        public int Id { get; set; }
        public int HotelId { get; set; }
        public HotelService Type { get; set; }
        // 0 means that it is included in the room price.
        public decimal Price { get; set; }
        // Optional details, e.g. "Up to 2 pets, 15 USD per night".
        public string? Description { get; set; }

        // A paid facility is charged for every night of the stay; the airport shuttle once per stay.
        public static bool ChargedOncePerStay(HotelService type) => type == HotelService.AirportShuttle;

        public decimal PriceForStay(int nights) => ChargedOncePerStay(Type) ? Price : Price * nights;
    }
}
