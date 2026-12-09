using Application.Settings;
using Core.Entities;
using Microsoft.Extensions.Options;

namespace Application.UseCases.Commands.Chat
{
    /// <summary>A file as it came from the sender: the name is only a suggestion, the type is found from the bytes.</summary>
    public sealed record NewChatAttachment(string? FileName, byte[] Data);

    public class AddMessageCommand : ICommand<ChatMessage>
    {
        public Guid ChatId { get; }
        public string ConnectionId { get; }
        public string UserId { get; }
        public string UserName { get; }
        public string Message { get; }
        public IReadOnlyList<NewChatAttachment> Attachments { get; }

        public AddMessageCommand(Guid chatId, string connectionid, string userId, string username, string message,
            IReadOnlyList<NewChatAttachment>? attachments = null)
        {
            ChatId = chatId;
            ConnectionId = connectionid;
            UserId = userId;
            UserName = username;
            Message = message;
            Attachments = attachments ?? [];
        }
    }

    public class AddMessageCommandValidator : AbstractValidator<AddMessageCommand>
    {
        public const int MaxMessageLength = 2000;

        public AddMessageCommandValidator(IOptions<ChatAttachmentSettings> options)
        {
            var settings = options.Value;

            RuleFor(c => c.Message)
                .MaximumLength(MaxMessageLength);

            RuleFor(c => c)
                .Must(c => !string.IsNullOrWhiteSpace(c.Message) || c.Attachments.Count > 0)
                .WithName("Message")
                .WithMessage("A message needs text or at least one file.");

            // Each file's type and size are checked by IChatFileProcessor, which has to read the file anyway.
            RuleFor(c => c.Attachments.Count)
                .LessThanOrEqualTo(settings.MaxFilesPerMessage)
                .WithName("Attachments")
                .WithMessage($"At most {settings.MaxFilesPerMessage} files can be attached to one message.");
        }
    }
}
