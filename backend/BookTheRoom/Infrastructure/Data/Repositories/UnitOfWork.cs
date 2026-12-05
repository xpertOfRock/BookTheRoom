using Application.Exceptions;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Infrastructure.Data.Repositories
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly ApplicationDbContext _context;

        public UnitOfWork
        (
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext context
        )
        {
            _context = context;

            Apartments = new ApartmentRepository(_context);
            Hotels = new HotelRepository(_context);
            Rooms = new RoomRepository(_context);
            Orders = new OrderRepository(_context);
            Comments = new CommentRepository(_context, userManager);
            Chats = new ChatRepository(_context);
            Outbox = new OutboxRepository(_context);
        }

        public IHotelRepository Hotels { get; private set; }
        public IRoomRepository Rooms { get; private set; }
        public IOrderRepository Orders { get; private set; }
        public IApartmentRepository Apartments { get; private set; }
        public ICommentRepository Comments { get; private set; }
        public IChatRepository Chats { get; private set; }
        public IOutboxRepository Outbox { get; private set; }

        public async Task SaveChangesAsync(CancellationToken token = default)
        {
            try
            {
                await _context.SaveChangesAsync(token);
            }
            catch (Exception ex) when (IsSerializationFailure(ex))
            {
                throw new ConcurrencyConflictException("The data was modified by a concurrent request.", ex);
            }
        }
        public async Task BeginTransactionAsync(System.Data.IsolationLevel isolationLevel = System.Data.IsolationLevel.ReadCommitted)
        {
            await _context.Database.BeginTransactionAsync(isolationLevel);
        }

        public async Task CommitAsync()
        {
            var transaction = _context.Database.CurrentTransaction
                ?? throw new InvalidOperationException("There is no active transaction to commit.");

            try
            {
                await transaction.CommitAsync();
            }
            catch (Exception ex) when (IsSerializationFailure(ex))
            {
                throw new ConcurrencyConflictException("The data was modified by a concurrent request.", ex);
            }
        }

        // Safe to call when the transaction was already committed or never started
        // (e.g. from a catch block): in that case there is nothing to roll back.
        public async Task RollbackAsync()
        {
            var transaction = _context.Database.CurrentTransaction;

            if (transaction is null) return;

            await transaction.RollbackAsync();

            // Entities of the cancelled transaction must not be written by the next SaveChanges on the
            // same context (e.g. the event of a status change that never happened).
            _context.ChangeTracker.Clear();
        }

        // Conflicts caused by concurrent requests:
        //  - 40001: serialization failure between Serializable transactions;
        //  - 23P01: exclusion constraint violation (e.g. overlapping room bookings);
        //  - 40P01: deadlock. Parallel inserts that violate an exclusion constraint wait for each other,
        //    and PostgreSQL may end that by cancelling one of them.
        // EF wraps them into DbUpdateException on SaveChanges; Commit throws them directly.
        private static bool IsSerializationFailure(Exception ex)
        {
            for (var current = ex; current is not null; current = current.InnerException)
            {
                if (current is PostgresException
                    {
                        SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.DeadlockDetected
                    })
                    return true;
            }

            return false;
        }
        public void DiscardChanges() => _context.ChangeTracker.Clear();

        public void Dispose()
        {
            _context.Dispose();
        }
    }
}
