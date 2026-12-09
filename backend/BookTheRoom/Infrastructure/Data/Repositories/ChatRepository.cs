namespace Infrastructure.Data.Repositories
{
    // Data access only. Caching is handled by the use-case handlers.
    public class ChatRepository(ApplicationDbContext context) : IChatRepository
    {
        public async Task<List<Chat>> GetChatsByApartmentId(int apartmentId, CancellationToken token = default)
        {
            return await context.Chats
                .Where(c => c.ApartmentId == apartmentId)
                .AsNoTracking()
                .ToListAsync(token);
        }

        public async Task<Chat> CreateChat(List<string> userIds, int? apartmentId = null, CancellationToken token = default)
        {
            var chat = new Chat
            {
                Id = Guid.NewGuid(),
                ApartmentId = apartmentId,
                UsersId = userIds
            };
            var result = await context.Chats.AddAsync(chat, token);

            return result.Entity;
        }

        public async Task<Chat> GetChatById(Guid chatId, CancellationToken token = default)
        {
            var chat = await context.Chats
                .AsNoTracking()
                .Include(x => x.Messages!.OrderBy(m => m.CreatedAt))
                    .ThenInclude(m => m.Attachments)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x => x.Id == chatId, token);

            if (chat is null) throw new EntityNotFoundException<Chat>();

            return chat;
        }

        public async Task AddMessage(ChatMessage message, IEnumerable<ChatAttachmentContent>? contents = null, CancellationToken token = default)
        {
            await context.Messages.AddAsync(message, token);

            if (contents is not null) await context.ChatAttachmentContents.AddRangeAsync(contents, token);
        }

        public async Task<(ChatAttachment Attachment, byte[] Data)> GetAttachment(Guid chatId, Guid attachmentId, CancellationToken token = default)
        {
            // The attachment must belong to a message of this chat: an id from another chat finds nothing.
            var found = await (
                from attachment in context.ChatAttachments
                join message in context.Messages on attachment.MessageId equals message.Id
                join content in context.ChatAttachmentContents on attachment.Id equals content.AttachmentId
                where attachment.Id == attachmentId && message.ChatId == chatId
                select new { attachment, content.Data })
                .AsNoTracking()
                .FirstOrDefaultAsync(token);

            if (found is null) throw new EntityNotFoundException<ChatAttachment>();

            return (found.attachment, found.Data);
        }

        public async Task<Chat?> GetExistingChatByUserId(string userId, int apartmentId, CancellationToken token = default)
        {
            return await context.Chats
                .AsNoTracking()
                .Include(x => x.Messages!.OrderBy(m => m.CreatedAt))
                    .ThenInclude(m => m.Attachments)
                .AsSplitQuery()
                .FirstOrDefaultAsync(x =>
                    x.UsersId.Contains(userId) &&
                    x.ApartmentId != null &&
                    x.ApartmentId == apartmentId, token);
        }
    }
}
