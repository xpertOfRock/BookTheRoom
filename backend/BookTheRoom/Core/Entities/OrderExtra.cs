using Core.Enums;
using Core.Interfaces;

namespace Core.Entities
{
    /// <summary>A paid facility of the hotel that the guest added to the booking.</summary>
    public class OrderExtra : IEntity
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public HotelService Type { get; set; }
        // What the guest paid for it for the whole stay; the hotel may change its prices later.
        public decimal Price { get; set; }
    }
}
