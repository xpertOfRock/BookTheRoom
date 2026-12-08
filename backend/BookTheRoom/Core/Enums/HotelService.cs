using System.Text.Json.Serialization;

namespace Core.Enums
{
    /// <summary>
    /// What a hotel offers to every guest: included in the room price (price 0) or for a small extra charge.
    /// Stored as text, so a value may be renamed only together with a migration that renames it in the database.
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
