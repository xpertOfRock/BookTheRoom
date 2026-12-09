using Api.Chat.Interfaces;
using Api.Chat.Models;
using Application.UseCases.Commands.Chat;
using Application.UseCases.Queries.Chat;
using Microsoft.AspNetCore.SignalR;

namespace Api.Chat.Hubs
{
    [Authorize]
    public class ApartmentChatHub(ISender sender) : Hub<IChatClient>
    {
        public async Task JoinChat(UserConnection connection)
        {
            var chatId = await EnsureCurrentUserIsParticipant(connection.ChatId);

            await Groups.AddToGroupAsync(Context.ConnectionId, chatId.ToString());

            // Remembered for this connection, so that frequent events (typing) need no database check.
            Context.Items[JoinedKey(chatId)] = true;
        }

        public async Task SendMessage(SendMessageRequest request)
        {
            var chatId = await EnsureCurrentUserIsParticipant(request.ChatId);

            var userId = Context.UserIdentifier!;

            var username = Context.User!.GetUsername()
                ?? throw new HubException("Username claim is missing.");

            var text = request.Message?.Trim();

            if (string.IsNullOrEmpty(text)) throw new HubException("Message cannot be empty.");

            if (text.Length > AddMessageCommandValidator.MaxMessageLength)
                throw new HubException($"A message can be at most {AddMessageCommandValidator.MaxMessageLength} characters long.");

            var message = await sender.Send(new AddMessageCommand(chatId, Context.ConnectionId, userId, username, text));

            await Clients
                .Group(chatId.ToString())
                .ReceiveMessage(message.Id, userId, username, text, message.CreatedAt, Context.ConnectionId, message.Attachments);
        }

        /// <summary>
        /// "Typing…" for the other participant. Nothing is stored; only a connection that has joined the chat
        /// (and so passed the participant check) can send it, and the sender's own connection doesn't get it back.
        /// </summary>
        public async Task Typing(string chatId)
        {
            if (!Guid.TryParse(chatId, out var id) || !Context.Items.ContainsKey(JoinedKey(id))) return;

            var username = Context.User!.GetUsername() ?? string.Empty;

            await Clients.OthersInGroup(id.ToString()).UserTyping(id.ToString(), Context.UserIdentifier!, username);
        }

        private static string JoinedKey(Guid chatId) => $"joined:{chatId}";

        // Throws HubException (delivered to the client) if the chat id is invalid
        // or the current user is not one of the chat participants.
        private async Task<Guid> EnsureCurrentUserIsParticipant(string? rawChatId)
        {
            var userId = Context.UserIdentifier
                ?? throw new HubException("Unauthorized.");

            if (!Guid.TryParse(rawChatId, out var chatId))
                throw new HubException("Invalid chat id.");

            var chat = await sender.Send(new GetChatByIdQuery(chatId));

            if (chat.UsersId is null || !chat.UsersId.Contains(userId))
                throw new HubException("You are not a participant of this chat.");

            return chatId;
        }
    }
}
