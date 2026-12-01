namespace Infrastructure.Exceptions
{
    // Non-generic base so callers can catch "any entity not found"
    // (generic types are not covariant: EntityNotFoundException<Hotel> is not EntityNotFoundException<IEntity>).
    public abstract class EntityNotFoundException : Exception
    {
        protected EntityNotFoundException(string message) : base(message) { }
    }

    public class EntityNotFoundException<T> : EntityNotFoundException where T : class
    {
        public EntityNotFoundException() : base($"Object of {typeof(T).Name} type is not found.")
        {
        }
    }
}
