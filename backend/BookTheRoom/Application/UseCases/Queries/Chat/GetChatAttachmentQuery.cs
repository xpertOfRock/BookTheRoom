using Core.Entities;

namespace Application.UseCases.Queries.Chat
{
    /// <summary>
    /// A file from a chat, with its bytes. Not cached: files are opened rarely and can be large.
    /// The caller checks that the user is a participant of the chat.
    /// </summary>
    public sealed record GetChatAttachmentQuery(Guid ChatId, Guid AttachmentId) : IQuery<ChatAttachmentFile>;

    public sealed record ChatAttachmentFile(ChatAttachment Attachment, byte[] Data);

    public class GetChatAttachmentQueryHandler(IUnitOfWork unitOfWork) : IQueryHandler<GetChatAttachmentQuery, ChatAttachmentFile>
    {
        public async Task<ChatAttachmentFile> Handle(GetChatAttachmentQuery query, CancellationToken token)
        {
            var (attachment, data) = await unitOfWork.Chats.GetAttachment(query.ChatId, query.AttachmentId, token);

            return new ChatAttachmentFile(attachment, data);
        }
    }
}
