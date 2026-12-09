using Application.Caching;
using Application.UseCases.Commands.Chat;
using Core.Entities;

namespace Application.UseCases.Handlers.CommandHandlers.Chat
{
    public class AddMessageCommandHandler(IUnitOfWork unitOfWork, ICacheService cache, IChatFileProcessor files)
        : ICommandHandler<AddMessageCommand, ChatMessage>
    {
        public async Task<ChatMessage> Handle(AddMessageCommand command, CancellationToken cancellationToken)
        {
            // Every file is checked (and photos compressed) before anything is written: one bad file refuses the message.
            var processed = new List<ProcessedChatFile>();
            foreach (var file in command.Attachments)
            {
                var result = await files.ProcessAsync(file.FileName, file.Data, cancellationToken);
                if (!result.IsSuccess) throw new ValidationException(result.Message);
                processed.Add(result.File!);
            }

            await unitOfWork.BeginTransactionAsync();

            try
            {
                var message = new ChatMessage
                {
                    Id = Guid.NewGuid(),
                    ChatId = command.ChatId,
                    ConnectionId = command.ConnectionId,
                    UserId = command.UserId,
                    UserName = command.UserName,
                    Message = command.Message,
                    CreatedAt = DateTime.UtcNow,
                };

                var contents = new List<ChatAttachmentContent>();
                foreach (var file in processed)
                {
                    var attachment = new ChatAttachment
                    {
                        Id = Guid.NewGuid(),
                        MessageId = message.Id,
                        FileName = file.FileName,
                        ContentType = file.ContentType,
                        Size = file.Data.LongLength,
                    };
                    message.Attachments.Add(attachment);
                    contents.Add(new ChatAttachmentContent { AttachmentId = attachment.Id, Data = file.Data });
                }

                // The message, its files and their bytes are saved together or not at all.
                await unitOfWork.Chats.AddMessage(message, contents, cancellationToken);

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
