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
                .Include(x => x.Messages)
                .FirstOrDefaultAsync(x => x.Id == chatId, token);

            if (chat is null) throw new EntityNotFoundException<Chat>();

            return chat;
        }

        public async Task AddMessage(ChatMessage message, CancellationToken token = default)
        {
            await context.Messages.AddAsync(message, token);
        }

        public async Task<Chat?> GetExistingChatByUserId(string userId, int apartmentId, CancellationToken token = default)
        {
            return await context.Chats
                .AsNoTracking()
                .Include(x => x.Messages)
                .FirstOrDefaultAsync(x =>
                    x.UsersId.Contains(userId) &&
                    x.ApartmentId != null &&
                    x.ApartmentId == apartmentId, token);
        }
    }
}
