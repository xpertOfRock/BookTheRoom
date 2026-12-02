using Microsoft.EntityFrameworkCore;

namespace Shared.Messaging.RabbitMq
{
    public interface IMessagePublisher
    {
        /// <summary>Completes only after the broker has confirmed that it stored the message.</summary>
        Task PublishAsync(MessageEnvelope message, CancellationToken token = default);
    }

    /// <summary>Publishes pending outbox events and marks them as processed.</summary>
    public class OutboxProcessor<TContext>(TContext context, IMessagePublisher publisher) where TContext : DbContext
    {
        public const int BatchSize = 50;

        // Far longer than any redelivery, so old rows can't be needed for deduplication.
        private static readonly TimeSpan Retention = TimeSpan.FromDays(30);

        public async Task DeleteOldAsync(CancellationToken token = default)
        {
            var border = DateTimeOffset.UtcNow - Retention;
            await context.Set<OutboxMessage>().Where(m => m.ProcessedAt < border).ExecuteDeleteAsync(token);
            await context.Set<InboxMessage>().Where(m => m.ProcessedAt < border).ExecuteDeleteAsync(token);
        }

        /// <summary>
        /// Returns the number of published events. If the process dies after publishing but before the commit,
        /// the events are published again with the same MessageId, and consumers skip them by their inbox.
        /// </summary>
        public async Task<int> PublishBatchAsync(CancellationToken token = default)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(token);

            // SKIP LOCKED: several API instances can drain the outbox without publishing the same rows twice.
            var messages = await context.Set<OutboxMessage>()
                .FromSqlInterpolated($"""
                    SELECT * FROM "OutboxMessages"
                    WHERE "ProcessedAt" IS NULL
                    ORDER BY "Id"
                    LIMIT {BatchSize}
                    FOR UPDATE SKIP LOCKED
                    """)
                .AsNoTracking()
                .ToListAsync(token);

            var published = new List<long>();

            try
            {
                foreach (var message in messages)
                {
                    await publisher.PublishAsync(message.ToEnvelope(), token);
                    published.Add(message.Id);
                }
            }
            finally
            {
                // Keep what was confirmed even if the broker went down in the middle of the batch.
                if (published.Count > 0)
                {
                    await context.Set<OutboxMessage>()
                        .Where(m => published.Contains(m.Id))
                        .ExecuteUpdateAsync(e => e.SetProperty(m => m.ProcessedAt, DateTimeOffset.UtcNow), CancellationToken.None);

                    await transaction.CommitAsync(CancellationToken.None);
                }
            }

            return published.Count;
        }
    }
}
