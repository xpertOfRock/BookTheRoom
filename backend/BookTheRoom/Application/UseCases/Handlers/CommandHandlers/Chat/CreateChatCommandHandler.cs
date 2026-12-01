using Application.Caching;
using Application.UseCases.Commands.Chat;

namespace Application.UseCases.Handlers.CommandHandlers.Chat
{
    public class CreateChatCommandHandler(IUnitOfWork unitOfWork, ICacheService cache) : IRequestHandler<CreateChatCommand, Core.Entities.Chat>
    {
        public async Task<Core.Entities.Chat> Handle(CreateChatCommand request, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                var result = await unitOfWork.Chats.CreateChat(request.UsersId, request.ApartmentId, cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // The cached apartment contains its chats.
                if (request.ApartmentId is not null)
                {
                    await cache.RemoveAsync(CacheKeys.Apartment(request.ApartmentId.Value), cancellationToken);
                }

                return result;
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the chat.", ex);
            }
        }
    }
}
