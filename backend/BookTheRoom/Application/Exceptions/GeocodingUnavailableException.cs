namespace Application.Exceptions
{
    // Thrown by IAddressService when the map provider cannot be reached, rejects the key or
    // rate-limits us. "Nothing found" is not an error: it is returned as null / an empty list.
    public class GeocodingUnavailableException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
