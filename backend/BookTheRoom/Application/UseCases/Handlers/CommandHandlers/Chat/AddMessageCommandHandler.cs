using Application.Caching;
using Application.UseCases.Commands.Chat;
using Core.Entities;

namespace Application.UseCases.Handlers.CommandHandlers.Chat
{
    public class AddMessageCommandHandler(IUnitOfWork unitOfWork, ICacheService cache) : ICommandHandler<AddMessageCommand, ChatMessage>
    {
        public async Task<ChatMessage> Handle(AddMessageCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                var message = new ChatMessage
                {
                    ChatId = command.ChatId,
                    ConnectionId = command.ConnectionId,
                    UserId = command.UserId,
                    UserName = command.UserName,
                    Message = command.Message,
                    CreatedAt = DateTime.UtcNow,
                };

                await unitOfWork.Chats.AddMessage(message, cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // The cached chat contains its messages.
                await cache.RemoveAsync(CacheKeys.Chat(command.ChatId), cancellationToken);

                return message;
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the message.", ex);
            }
        }
    }
}
