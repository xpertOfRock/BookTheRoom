using System.Text.Json.Serialization;

namespace Core.Enums
{
    /// <summary>
    /// What a hotel offers to every guest: included in the room price (price 0) or for a small extra charge.
    /// Apartments use the same list for their amenities, always included in the price.
    /// Stored as text (hotels and apartments), so a value may be renamed only together with a migration that renames it in the database.
    /// The API reads and writes it by name too, e.g. "Breakfast".
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum HotelService
    {
        FreeWifi,
        AirConditioning,
        Pool,
        Parking,
        Breakfast,
        HalfBoard,
        AllInclusive,
        Minibar,
        PetsAllowed,
        AirportShuttle,
        Spa,
        FitnessCenter,
        Restaurant,
        RoomService
    }
}
