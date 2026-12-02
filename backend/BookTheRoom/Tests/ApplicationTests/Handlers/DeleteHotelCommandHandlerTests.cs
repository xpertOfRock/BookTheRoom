using Application.Interfaces;
using Application.UseCases.Commands.Hotel;
using Application.UseCases.Handlers.CommandHandlers.Hotel;
using Core.Interfaces;
using Core.TasksResults;

namespace Tests.ApplicationTests.Handlers
{
    // Unit tests for DeleteHotelCommandHandler.
    // Verifies the transaction branching logic: commit on success, rollback on failure,
    // and exception wrapping — all without touching a real database.
    public class DeleteHotelCommandHandlerTests
    {
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<IHotelRepository> _hotels = new();
        private readonly Mock<IOrderRepository> _orders = new();

        [Fact]
        public async Task Handle_WhenHotelHasActiveBookings_RefusesWithConflict_AndKeepsEverything()
        {
            _orders.Setup(o => o.CountActiveBookings(42, null, It.IsAny<CancellationToken>())).ReturnsAsync(2);

            var result = await _handler.Handle(new DeleteHotelCommand(42), CancellationToken.None);

            var fail = Assert.IsType<Fail>(result);
            Assert.Equal(Core.Enums.ErrorStatuses.ConflictError, fail.Status);
            Assert.Contains("2 active bookings", fail.Message);
            _hotels.Verify(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
            _photoService.Verify(p => p.DeletePhotosAsync(It.IsAny<IEnumerable<string>?>()), Times.Never);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }
        private readonly Mock<ICacheService> _cache = new();
        private readonly Mock<IPhotoService> _photoService = new();
        private readonly DeleteHotelCommandHandler _handler;

        private static readonly List<string> ExistingImages = new() { "https://res.cloudinary.com/x/hotel.jpg" };

        public DeleteHotelCommandHandlerTests()
        {
            _unitOfWork.Setup(u => u.Hotels).Returns(_hotels.Object);
            _unitOfWork.Setup(u => u.Orders).Returns(_orders.Object); // no active bookings by default
            _unitOfWork.Setup(u => u.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>()))
                       .Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.CommitAsync()).Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.RollbackAsync()).Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            _hotels.Setup(r => r.GetById(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new Core.Entities.Hotel
                   {
                       Id = 42,
                       Images = ExistingImages,
                       Rooms = new List<Core.Entities.Room> { new() { HotelId = 42, Number = 7 } }
                   });

            _handler = new DeleteHotelCommandHandler(_unitOfWork.Object, _cache.Object, _photoService.Object);
        }

        [Fact]
        public async Task Handle_WhenDeletionSucceeds_InvalidatesHotelAndRoomsAndDeletesImages()
        {
            _hotels
                .Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Success("deleted"));

            await _handler.Handle(new DeleteHotelCommand(42), CancellationToken.None);

            _cache.Verify(c => c.RemoveAsync("hotel-42", It.IsAny<CancellationToken>()), Times.Once);
            _cache.Verify(c => c.RemoveAsync("hotel-42-room-7", It.IsAny<CancellationToken>()), Times.Once);
            _photoService.Verify(p => p.DeletePhotosAsync(ExistingImages), Times.Once);
        }

        [Fact]
        public async Task Handle_WhenDeleteFails_DoesNotTouchImagesOrCache()
        {
            _hotels
                .Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Fail("not deleted"));

            await _handler.Handle(new DeleteHotelCommand(42), CancellationToken.None);

            _photoService.Verify(p => p.DeletePhotosAsync(It.IsAny<IEnumerable<string>?>()), Times.Never);
            _cache.Verify(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenDeletionSucceeds_CommitsTransaction()
        {
            _hotels
                .Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Success("Entity 'Hotel' was deleted successfully."));

            var command = new DeleteHotelCommand(id: 1);

            IResult result = await _handler.Handle(command, CancellationToken.None);

            Assert.True(result.IsSuccess);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Once);
            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenHotelNotFound_RollsBackAndReturnsFail()
        {
            _hotels
                .Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Fail("Hotel with this ID doesn't exist."));

            var command = new DeleteHotelCommand(id: 99);

            IResult result = await _handler.Handle(command, CancellationToken.None);

            Assert.False(result.IsSuccess);
            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrows_WrapsExceptionAndRollsBack()
        {
            _hotels
                .Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("database is down"));

            var command = new DeleteHotelCommand(id: 1);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _handler.Handle(command, CancellationToken.None));

            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_PassesCorrectIdToRepository()
        {
            _hotels
                .Setup(r => r.Delete(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Success("deleted"));

            var command = new DeleteHotelCommand(id: 42);

            await _handler.Handle(command, CancellationToken.None);

            _hotels.Verify(r => r.Delete(42, It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
