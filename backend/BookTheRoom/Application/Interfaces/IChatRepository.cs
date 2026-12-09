namespace Application.Interfaces
{
    public interface IChatRepository
    {
        Task<List<Chat>> GetChatsByApartmentId(int apartmentId, CancellationToken token = default);
        Task<Chat> CreateChat(List<string> userIds, int? apartmentId, CancellationToken token = default);
        Task<Chat?> GetExistingChatByUserId(string userId, int apartmentId, CancellationToken token = default);
        /// <summary>Adds the message with its attachments; <paramref name="contents"/> are the attachments' bytes.</summary>
        Task AddMessage(ChatMessage message, IEnumerable<ChatAttachmentContent>? contents = null, CancellationToken token = default);

        /// <summary>The file and its bytes; throws "not found" if there is no such attachment in this chat.</summary>
        Task<(ChatAttachment Attachment, byte[] Data)> GetAttachment(Guid chatId, Guid attachmentId, CancellationToken token = default);
        Task<Chat> GetChatById(Guid chatId, CancellationToken token = default);
    }
}
