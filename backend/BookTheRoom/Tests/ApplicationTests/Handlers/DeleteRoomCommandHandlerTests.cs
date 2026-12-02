using Application.Interfaces;
using Application.UseCases.Commands.Room;
using Application.UseCases.Handlers.CommandHandlers.Room;
using Core.Interfaces;
using Core.TasksResults;

namespace Tests.ApplicationTests.Handlers
{
    // Unit tests for DeleteRoomCommandHandler.
    public class DeleteRoomCommandHandlerTests
    {
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<IRoomRepository> _rooms = new();
        private readonly Mock<IOrderRepository> _orders = new();

        [Fact]
        public async Task Handle_WhenRoomHasActiveBookings_RefusesWithConflict()
        {
            _orders.Setup(o => o.CountActiveBookings(1, 101, It.IsAny<CancellationToken>())).ReturnsAsync(1);

            var result = await _handler.Handle(new DeleteRoomCommand(1, 101), CancellationToken.None);

            var fail = Assert.IsType<Fail>(result);
            Assert.Equal(Core.Enums.ErrorStatuses.ConflictError, fail.Status);
            Assert.Contains("1 active booking", fail.Message);
            _rooms.Verify(r => r.Delete(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }
        private readonly DeleteRoomCommandHandler _handler;

        public DeleteRoomCommandHandlerTests()
        {
            _unitOfWork.Setup(u => u.Rooms).Returns(_rooms.Object);
            _unitOfWork.Setup(u => u.Orders).Returns(_orders.Object); // no active bookings by default
            _unitOfWork.Setup(u => u.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>()))
                       .Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.CommitAsync()).Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.RollbackAsync()).Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            _rooms.Setup(r => r.GetById(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Core.Entities.Room { HotelId = 1, Number = 101, Images = new List<string> { "img" } });

            _handler = new DeleteRoomCommandHandler(_unitOfWork.Object, _cache.Object, _photoService.Object);
        }

        private readonly Mock<ICacheService> _cache = new();
        private readonly Mock<IPhotoService> _photoService = new();

        [Fact]
        public async Task Handle_WhenDeleteSucceeds_InvalidatesRoomAndHotelCache()
        {
            _rooms.Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Success("Room was deleted."));

            await _handler.Handle(new DeleteRoomCommand(1, 101), CancellationToken.None);

            _cache.Verify(c => c.RemoveAsync("hotel-1-room-101", It.IsAny<CancellationToken>()), Times.Once);
            _cache.Verify(c => c.RemoveAsync("hotel-1", It.IsAny<CancellationToken>()), Times.Once);
            _photoService.Verify(p => p.DeletePhotosAsync(It.IsAny<IEnumerable<string>?>()), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenDeleteSucceeds_CommitsAndReturnsSuccess()
        {
            _rooms.Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Success("Room was deleted."));

            var result = await _handler.Handle(new DeleteRoomCommand(1, 101), CancellationToken.None);

            Assert.True(result.IsSuccess);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Once);
            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenRoomNotFound_RollsBackAndReturnsFail()
        {
            _rooms.Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Fail("Room not found."));

            var result = await _handler.Handle(new DeleteRoomCommand(1, 999), CancellationToken.None);

            Assert.False(result.IsSuccess);
            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrows_WrapsExceptionAndRollsBack()
        {
            _rooms.Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                  .ThrowsAsync(new Exception("unexpected"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _handler.Handle(new DeleteRoomCommand(1, 101), CancellationToken.None));

            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_PassesCorrectHotelIdAndNumberToRepository()
        {
            _rooms.Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Success("deleted"));

            await _handler.Handle(new DeleteRoomCommand(hotelId: 5, number: 302), CancellationToken.None);

            _rooms.Verify(r => r.Delete(5, 302, It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
