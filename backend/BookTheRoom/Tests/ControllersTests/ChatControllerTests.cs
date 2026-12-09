using Api.Chat.Hubs;
using Api.Chat.Interfaces;
using Api.Contracts.Chat;
using Api.Controllers;
using Application.UseCases.Commands.Chat;
using Application.UseCases.Queries.Chat;
using Core.Entities;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace Tests.ControllersTests
{
    // Unit tests for ChatController.
    // Covers: missing userId → 401, userId not in participants → 400,
    // invalid GUID → 400, happy paths → 200.
    public class ChatControllerTests
    {
        private readonly Mock<IMediator> _sender = new();
        private readonly Mock<IHubContext<ApartmentChatHub, IChatClient>> _hub = new();
        private readonly Mock<IChatClient> _group = new();

        private ChatController BuildController(string? userId = "user-001")
        {
            var claims = new List<Claim>();
            if (userId != null)
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
                claims.Add(new Claim(ClaimTypes.Name, "guest"));
            }

            var identity = new ClaimsIdentity(claims,
                userId != null ? "TestAuth" : string.Empty);
            var principal = new ClaimsPrincipal(identity);
            var httpContext = new DefaultHttpContext { User = principal };

            var accessorMock = new Mock<IHttpContextAccessor>();
            accessorMock.Setup(a => a.HttpContext).Returns(httpContext);

            var controller = new ChatController(_sender.Object, accessorMock.Object, _hub.Object);
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            return controller;
        }

        private static readonly Chat SampleChat = new Chat
        {
            Id = Guid.NewGuid(),
            UsersId = new List<string> { "user-001" }
        };

        // POST /api/chat

        [Fact]
        public async Task CreateChat_WhenUserNotInParticipants_ReturnsBadRequest()
        {
            var request = new CreateChatRequest(
                UserIds: new List<string> { "other-user" },
                ApartmentId: 1);

            var result = await BuildController(userId: "user-001").CreateChat(request);

            Assert.IsType<BadRequestResult>(result);
        }

        [Fact]
        public async Task CreateChat_WhenUserIdMissing_ReturnsUnauthorized()
        {
            var request = new CreateChatRequest(
                UserIds: new List<string> { "user-001" },
                ApartmentId: 1);

            var result = await BuildController(userId: null).CreateChat(request);

            Assert.IsType<UnauthorizedResult>(result);
        }

        [Fact]
        public async Task CreateChat_WhenUserInParticipants_ReturnsOk()
        {
            _sender.Setup(s => s.Send(It.IsAny<CreateChatCommand>(), default))
                   .ReturnsAsync(SampleChat);

            var request = new CreateChatRequest(
                UserIds: new List<string> { "user-001", "user-002" },
                ApartmentId: 1);

            var result = await BuildController(userId: "user-001").CreateChat(request);

            Assert.IsType<OkObjectResult>(result);
        }

        // GET /api/chat/apartment-chats/{apartmentId}

        [Fact]
        public async Task GetApartmentChatByUserId_WhenUserIdMissing_ReturnsUnauthorized()
        {
            var result = await BuildController(userId: null)
                .GetApartmentChatByUserId(apartmentId: 1);

            Assert.IsType<UnauthorizedResult>(result);
        }

        [Fact]
        public async Task GetApartmentChatByUserId_WhenAuthenticated_ReturnsOk()
        {
            _sender.Setup(s => s.Send(It.IsAny<GetChatByUserIdQuery>(), default))
                   .ReturnsAsync(SampleChat);

            var result = await BuildController().GetApartmentChatByUserId(1);

            Assert.IsType<OkObjectResult>(result);
        }

        // GET /api/chat/{chatId}

        [Fact]
        public async Task GetChatById_WhenInvalidGuid_ReturnsBadRequest()
        {
            var result = await BuildController().GetChatById("not-a-guid");

            Assert.IsType<BadRequestResult>(result);
        }

        [Fact]
        public async Task GetChatById_WhenUserIdMissing_ReturnsUnauthorized()
        {
            var result = await BuildController(userId: null)
                .GetChatById(Guid.NewGuid().ToString());

            Assert.IsType<UnauthorizedResult>(result);
        }

        [Fact]
        public async Task GetChatById_WithValidGuid_ReturnsOk()
        {
            _sender.Setup(s => s.Send(It.IsAny<GetChatByIdQuery>(), default))
                   .ReturnsAsync(SampleChat);

            var result = await BuildController().GetChatById(Guid.NewGuid().ToString());

            Assert.IsType<OkObjectResult>(result);
        }

        // POST /api/chat/{chatId}/messages

        private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

        private static IFormFile FormFile(string name, byte[] data) =>
            new FormFile(new MemoryStream(data), 0, data.Length, "files", name);

        [Fact]
        public async Task SendMessageWithFiles_WhenNotAParticipant_ReturnsForbid()
        {
            _sender.Setup(s => s.Send(It.IsAny<GetChatByIdQuery>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new Chat { Id = Guid.NewGuid(), UsersId = ["someone-else"] });

            var result = await BuildController().SendMessageWithFiles(Guid.NewGuid(), "hi", [FormFile("a.png", Png)], default);

            Assert.IsType<ForbidResult>(result);
            _sender.Verify(s => s.Send(It.IsAny<AddMessageCommand>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task SendMessageWithFiles_SavesTheFiles_AndDeliversTheMessageToTheChat()
        {
            var chatId = Guid.NewGuid();
            AddMessageCommand? sent = null;
            _sender.Setup(s => s.Send(It.IsAny<GetChatByIdQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(SampleChat);
            _sender.Setup(s => s.Send(It.IsAny<AddMessageCommand>(), It.IsAny<CancellationToken>()))
                   .Callback<IRequest<ChatMessage>, CancellationToken>((c, _) => sent = (AddMessageCommand)c)
                   .ReturnsAsync(new ChatMessage { Id = Guid.NewGuid(), ChatId = chatId, UserId = "user-001", UserName = "guest",
                                                   Message = "The contract", ConnectionId = "", Attachments = [new ChatAttachment()] });
            _hub.Setup(h => h.Clients.Group(chatId.ToString())).Returns(_group.Object);

            var result = await BuildController().SendMessageWithFiles(chatId, "  The contract ", [FormFile("photo.png", Png)], default);

            Assert.IsType<OkObjectResult>(result);
            Assert.Equal("The contract", sent!.Message);
            var file = Assert.Single(sent.Attachments);
            Assert.Equal("photo.png", file.FileName);
            Assert.Equal(Png, file.Data);
            _group.Verify(g => g.ReceiveMessage(It.IsAny<Guid>(), "user-001", "guest", "The contract", It.IsAny<DateTime>(), "",
                It.Is<IReadOnlyList<ChatAttachment>>(a => a.Count == 1)), Times.Once);
        }

        // GET /api/chat/{chatId}/attachments/{attachmentId}

        [Fact]
        public async Task GetAttachment_WhenNotAParticipant_ReturnsForbid()
        {
            _sender.Setup(s => s.Send(It.IsAny<GetChatByIdQuery>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new Chat { Id = Guid.NewGuid(), UsersId = ["someone-else"] });

            var result = await BuildController().GetAttachment(Guid.NewGuid(), Guid.NewGuid(), default);

            Assert.IsType<ForbidResult>(result);
            _sender.Verify(s => s.Send(It.IsAny<GetChatAttachmentQuery>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Theory]
        [InlineData("image/png", "photo.png", null)]
        [InlineData("application/pdf", "contract.pdf", "contract.pdf")]
        public async Task GetAttachment_ShowsPhotos_DownloadsDocuments_AndForbidsSniffing(string type, string name, string? downloadName)
        {
            _sender.Setup(s => s.Send(It.IsAny<GetChatByIdQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(SampleChat);
            _sender.Setup(s => s.Send(It.IsAny<GetChatAttachmentQuery>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new ChatAttachmentFile(new ChatAttachment { FileName = name, ContentType = type }, [1, 2, 3]));
            var controller = BuildController();

            var result = Assert.IsType<FileContentResult>(await controller.GetAttachment(Guid.NewGuid(), Guid.NewGuid(), default));

            Assert.Equal(type, result.ContentType);
            Assert.Equal(downloadName ?? string.Empty, result.FileDownloadName);
            Assert.Equal("nosniff", controller.Response.Headers.XContentTypeOptions.ToString());
            Assert.Equal("sandbox", controller.Response.Headers.ContentSecurityPolicy.ToString());
        }
    }
}
