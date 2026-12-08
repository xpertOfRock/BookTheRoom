using Core.Interfaces;
using Core.Enums;

namespace Core.Entities
{
    public class Order : IEntity
    {
        public int Id { get; set; }
        public decimal OverallPrice { get; set; }        
        public string? Email { get; set; } = null;
        public string? Phone { get; set; } = null;
        public string FirstName {  get; set; }
        public string LastName { get; set; }
        // Paid facilities of the hotel chosen at checkout; the free ones are not stored.
        public List<OrderExtra> Extras { get; set; } = [];
        public string? UserId { get; set; } = null;
        public int RoomNumber { get; set; }
        public int HotelId { get; set; }
        public DateTimeOffset CheckIn { get; set; }
        public DateTimeOffset CheckOut { get; set; }
        public DateTimeOffset CreatedAt { get; set; }

        // Who sold the room and the reservation number there; null for bookings made on this site.
        public string? PartnerName { get; set; }
        public Guid? ChannelReservationId { get; set; }


        public OrderStatus Status { get; set; }      
    }
}
