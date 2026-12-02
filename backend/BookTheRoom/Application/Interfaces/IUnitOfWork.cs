namespace Application.Interfaces
{
    public interface IUnitOfWork : IDisposable
    {
        IApartmentRepository Apartments { get; }
        IHotelRepository Hotels { get; }
        IRoomRepository Rooms { get; }
        IOrderRepository Orders { get; }
        ICommentRepository Comments { get; }
        IChatRepository Chats { get; }
        IOutboxRepository Outbox { get; }
        Task BeginTransactionAsync(System.Data.IsolationLevel isolationLevel = System.Data.IsolationLevel.ReadCommitted);
        Task CommitAsync();
        Task RollbackAsync();
        // Forgets unsaved changes, e.g. after a conflict inside a transaction that goes on.
        void DiscardChanges();
        Task SaveChangesAsync(CancellationToken token = default);
    }
}
