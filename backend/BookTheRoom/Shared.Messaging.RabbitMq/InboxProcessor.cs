using Microsoft.EntityFrameworkCore;

namespace Shared.Messaging.RabbitMq
{
    /// <summary>Runs a handler once per message and consumer, however many times the broker delivers it.</summary>
    public class InboxProcessor<TContext>(TContext context) where TContext : DbContext
    {
        /// <summary>
        /// Returns false for a duplicate. Database changes of the handler are atomic with the inbox record.
        /// Effects outside the database (an e-mail) are at-least-once: if the process dies between sending
        /// and the commit, the e-mail is sent again. No protocol can exclude that for SMTP.
        /// </summary>
        public async Task<bool> ProcessAsync(string consumer, MessageEnvelope message, IMessageHandler handler, CancellationToken token = default)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(token);

            // A concurrent delivery of the same message waits here until the first one commits or rolls back.
            var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "InboxMessages" ("MessageId", "Consumer", "ProcessedAt")
                VALUES ({message.MessageId}, {consumer}, {DateTimeOffset.UtcNow})
                ON CONFLICT DO NOTHING
                """, token);

            if (inserted == 0) return false;

            await handler.HandleAsync(message, token);

            await context.SaveChangesAsync(token);
            await transaction.CommitAsync(token);

            return true;
        }
    }
}
