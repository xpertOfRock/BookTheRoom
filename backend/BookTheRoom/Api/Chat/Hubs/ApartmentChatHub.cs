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
        }

        public async Task SendMessage(SendMessageRequest request)
        {
            var chatId = await EnsureCurrentUserIsParticipant(request.ChatId);

            var userId = Context.UserIdentifier!;

            var username = Context.User!.GetUsername()
                ?? throw new HubException("Username claim is missing.");

            var text = request.Message?.Trim();

            if (string.IsNullOrEmpty(text)) throw new HubException("Message cannot be empty.");

            var message = await sender.Send(new AddMessageCommand(chatId, Context.ConnectionId, userId, username, text));

            await Clients
                .Group(chatId.ToString())
                .ReceiveMessage(message.Id, userId, username, text, message.CreatedAt, Context.ConnectionId);
        }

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
