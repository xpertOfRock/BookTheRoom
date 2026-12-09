using Api.Chat.Hubs;
using Api.Chat.Interfaces;
using Api.Contracts.Chat;
using Application.Settings;
using Application.UseCases.Commands.Chat;
using Application.UseCases.Queries.Chat;
using Microsoft.AspNetCore.SignalR;

namespace Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ChatController : ControllerBase
    {
        private readonly ISender _sender;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IHubContext<ApartmentChatHub, IChatClient> _hub;
        public ChatController(
            ISender sender,
            IHttpContextAccessor httpContextAccessor,
            IHubContext<ApartmentChatHub, IChatClient> hub)
        {
            _sender = sender;
            _httpContextAccessor = httpContextAccessor;
            _hub = hub;
        }

        [HttpPost]
        [Authorize]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> CreateChat([FromBody] CreateChatRequest request)
        {
            var userId = _httpContextAccessor.HttpContext!.User.GetUserId() ?? string.Empty;

            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            if (!request.UserIds.Contains(userId)) return BadRequest();

            var result = await _sender.Send(new CreateChatCommand(request.UserIds, request.ApartmentId));

            return Ok(result);
        }
        [HttpGet("apartment-chats/{apartmentId}")]
        [Authorize]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> GetApartmentChatByUserId(int apartmentId)
        {
            var userId = _httpContextAccessor.HttpContext!.User.GetUserId() ?? string.Empty;

            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var result = await _sender.Send(new GetChatByUserIdQuery(userId, apartmentId));

            return Ok(result);
        }
        [HttpGet("{chatId}")]
        [Authorize]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> GetChatById(string chatId)
        {
            var userId = _httpContextAccessor.HttpContext!.User.GetUserId() ?? string.Empty;

            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var isSuccess = Guid.TryParse(chatId, out var resultChatId);

            if (!isSuccess) return BadRequest();

            var result = await _sender.Send(new GetChatByIdQuery(resultChatId));

            // Only chat participants may read its messages.
            if (result.UsersId is null || !result.UsersId.Contains(userId)) return Forbid();

            return Ok(result);
        }

        /// <summary>
        /// A message with files (photos, a contract as pdf/txt). Text-only messages go through the SignalR hub;
        /// files can't, so they come here as multipart/form-data and are then delivered to the chat the same way.
        /// </summary>
        [HttpPost("{chatId:guid}/messages")]
        [Authorize]
        [EnableRateLimiting("SlidingModify")]
        [RequestSizeLimit(ChatAttachmentSettings.MaxRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = ChatAttachmentSettings.MaxRequestBytes)]
        public async Task<IActionResult> SendMessageWithFiles(
            Guid chatId, [FromForm] string? message, [FromForm] List<IFormFile>? files, CancellationToken token)
        {
            var userId = User.GetUserId();
            var username = User.GetUsername();

            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(username)) return Unauthorized();

            if (!await IsParticipant(chatId, userId)) return Forbid();

            var attachments = new List<NewChatAttachment>();
            foreach (var file in files ?? [])
            {
                using var stream = new MemoryStream((int)file.Length);
                await file.CopyToAsync(stream, token);
                attachments.Add(new NewChatAttachment(file.FileName, stream.ToArray()));
            }

            var text = message?.Trim() ?? string.Empty;

            var saved = await _sender.Send(new AddMessageCommand(chatId, string.Empty, userId, username, text, attachments), token);

            await _hub.Clients
                .Group(chatId.ToString())
                .ReceiveMessage(saved.Id, userId, username, saved.Message, saved.CreatedAt, saved.ConnectionId, saved.Attachments);

            return Ok(saved);
        }

        /// <summary>
        /// A file from the chat, for its participants only. Files are private (a contract has names and passport
        /// data), so they are kept in the database and not on the public photo hosting.
        /// </summary>
        [HttpGet("{chatId:guid}/attachments/{attachmentId:guid}")]
        [Authorize]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> GetAttachment(Guid chatId, Guid attachmentId, CancellationToken token)
        {
            var userId = User.GetUserId();

            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            if (!await IsParticipant(chatId, userId)) return Forbid();

            var file = await _sender.Send(new GetChatAttachmentQuery(chatId, attachmentId), token);

            // The browser must not guess another type, and a file opened directly can't run scripts on our origin.
            Response.Headers.XContentTypeOptions = "nosniff";
            Response.Headers.ContentSecurityPolicy = "sandbox";
            Response.Headers.CacheControl = "private, max-age=86400";

            var contentType = file.Attachment.ContentType;

            // Photos are shown in the chat; documents are downloaded under their names.
            return contentType.StartsWith("image/", StringComparison.Ordinal)
                ? File(file.Data, contentType)
                : File(file.Data, contentType, file.Attachment.FileName);
        }

        private async Task<bool> IsParticipant(Guid chatId, string userId)
        {
            var chat = await _sender.Send(new GetChatByIdQuery(chatId));
            return chat.UsersId is not null && chat.UsersId.Contains(userId);
        }
    }
}
