using Application.Caching;
using Application.UseCases.Queries.Chat;

namespace Application.UseCases.Handlers.QueryHandlers.Chat
{
    public class GetChatByIdQueryHandler(IUnitOfWork unitOfWork, ICacheService cache) : IQueryHandler<GetChatByIdQuery, Core.Entities.Chat>
    {
        public async Task<Core.Entities.Chat> Handle(GetChatByIdQuery query, CancellationToken cancellationToken)
        {
            var key = CacheKeys.Chat(query.Id);

            var cached = await cache.GetAsync<Core.Entities.Chat>(key, cancellationToken);

            if (cached is not null) return cached;

            var chat = await unitOfWork.Chats.GetChatById(query.Id, cancellationToken);

            await cache.SetAsync(key, chat, cancellationToken);

            return chat;
        }
    }
}
