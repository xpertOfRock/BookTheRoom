using Core.Entities;

namespace Api.Chat.Interfaces
{
    /// <summary>Events the server sends to the browsers in a chat.</summary>
    public interface IChatClient
    {
        /// <param name="attachments">Only the file descriptions; the files are downloaded through the chat API.</param>
        Task ReceiveMessage(Guid id, string userId, string username, string message, DateTime createdAt, string connectionId,
            IReadOnlyList<ChatAttachment> attachments);

        /// <summary>The other participant is typing. Sent at most every few seconds while they type.</summary>
        Task UserTyping(string chatId, string userId, string username);
    }
}
