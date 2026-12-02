using Core.Interfaces;
using Core.ValueObjects;

namespace Core.Entities
{
    public class Hotel : IEntity
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public int Rating { get; set; }
        public bool HasPool { get; set; }
        public List<string>? Images { get; set; }
        
        public Address Address { get; set; }

        // WGS84 coordinates of the hotel (null for hotels that were created before the map was added).
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public List<Room>? Rooms { get; set; }
        public List<Comment>? Comments { get; set; }
        public List<Service>? Services { get; set; }
    }
}
