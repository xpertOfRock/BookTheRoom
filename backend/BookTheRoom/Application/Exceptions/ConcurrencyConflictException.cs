namespace Application.Exceptions
{
    // Thrown by the Unit of Work when the database rejects a transaction because of a
    // concurrent change (e.g. PostgreSQL serialization failure 40001). The operation
    // may be retried by the client.
    public class ConcurrencyConflictException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
