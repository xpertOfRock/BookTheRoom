using Application.Interfaces;
using Application.UseCases.Commands.Hotel;
using Application.UseCases.Handlers.CommandHandlers.Hotel;
using Core.Contracts;
using Core.Entities;
using Core.Interfaces;
using Core.TasksResults;
using Core.ValueObjects;

namespace Tests.ApplicationTests.Handlers
{
    public class CreateHotelCommandHandlerTests
    {
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<IHotelRepository> _hotels = new();
        private readonly Mock<IAddressService> _addressService = new();
        private readonly CreateHotelCommandHandler _handler;

        public CreateHotelCommandHandlerTests()
        {
            _unitOfWork.Setup(u => u.Hotels).Returns(_hotels.Object);
            _unitOfWork.Setup(u => u.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>()))
                       .Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.CommitAsync()).Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.RollbackAsync()).Returns(Task.CompletedTask);
            _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
                       .Returns(Task.CompletedTask);

            _handler = new CreateHotelCommandHandler(_unitOfWork.Object, _addressService.Object, new Mock<ICacheService>().Object);
        }

        private static CreateHotelCommand BuildCommand()
        {
            var request = new CreateHotelRequest(
                Name: "Grand Hotel",
                Description: "A pleasant place to stay.",
                Rating: 4,
                Services: [],
                Address: new Address("Ukraine", "Lviv Oblast", "Lviv", "Svobody Ave 1", "79000"),
                Images: new List<string> { "https://example.com/image1.jpg" });

            return new CreateHotelCommand(request);
        }

        [Fact]
        public async Task Handle_WhenRepositorySucceeds_CommitsAndReturnsSuccess()
        {
            _hotels
                .Setup(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Success("Entity 'Hotel' was created successfully."));

            IResult result = await _handler.Handle(BuildCommand(), CancellationToken.None);

            Assert.True(result.IsSuccess);
            _hotels.Verify(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()), Times.Once);
            _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Once);
            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenRepositoryFails_RollsBackAndDoesNotCommit()
        {
            _hotels
                .Setup(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Fail("Entity with this address and name already exists."));

            IResult result = await _handler.Handle(BuildCommand(), CancellationToken.None);

            Assert.False(result.IsSuccess);
            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenRepositoryThrows_WrapsExceptionAndRollsBack()
        {
            _hotels
                .Setup(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("database is down"));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _handler.Handle(BuildCommand(), CancellationToken.None));

            _unitOfWork.Verify(u => u.RollbackAsync(), Times.Once);
            _unitOfWork.Verify(u => u.CommitAsync(), Times.Never);
        }

        // ---- Address bound to coordinates ----

        private static readonly GeocodedAddress MapAddress = new(
            34.0954, -118.3762, "8440 Sunset Boulevard, West Hollywood, CA 90069, United States",
            "United States", "California", "West Hollywood", "8440 Sunset Boulevard", "90069");

        private static CreateHotelCommand BuildCommandWithPoint(Address address) =>
            new(new CreateHotelRequest("Mondrian", "Hotel on the Sunset Strip.", 4, [], address,
                new List<string> { "https://example.com/1.jpg" }, Latitude: 34.0954, Longitude: -118.3762));

        private void SetupAddSucceeds() =>
            _hotels
                .Setup(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Success("created"));

        [Fact]
        public async Task Handle_WithCoordinatesAndEmptyAddress_FillsAddressFromMapAndStoresPoint()
        {
            Hotel? added = null;
            _hotels
                .Setup(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()))
                .Callback<Hotel, CancellationToken>((h, _) => added = h)
                .ReturnsAsync(new Success("created"));
            _addressService
                .Setup(s => s.GetAddressAsync(34.0954, -118.3762, It.IsAny<CancellationToken>()))
                .ReturnsAsync(MapAddress);

            var result = await _handler.Handle(BuildCommandWithPoint(new Address("", "", "", "", "")), CancellationToken.None);

            Assert.True(result.IsSuccess);
            Assert.NotNull(added);
            Assert.Equal("United States", added!.Address.Country);
            Assert.Equal("California", added.Address.State);
            Assert.Equal("West Hollywood", added.Address.City);
            Assert.Equal("8440 Sunset Boulevard", added.Address.Street);
            Assert.Equal("90069", added.Address.PostalCode);
            Assert.Equal(34.0954, added.Latitude);
            Assert.Equal(-118.3762, added.Longitude);
        }

        [Fact]
        public async Task Handle_WithCoordinates_FieldsTypedByAdminWinOverTheMap()
        {
            Hotel? added = null;
            _hotels
                .Setup(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()))
                .Callback<Hotel, CancellationToken>((h, _) => added = h)
                .ReturnsAsync(new Success("created"));
            _addressService
                .Setup(s => s.GetAddressAsync(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(MapAddress);

            await _handler.Handle(
                BuildCommandWithPoint(new Address("", "", "Los Angeles", "", "")), CancellationToken.None);

            Assert.Equal("Los Angeles", added!.Address.City);
            Assert.Equal("90069", added.Address.PostalCode);
        }

        [Fact]
        public async Task Handle_WithCoordinatesAndCompleteAddress_DoesNotCallTheMap()
        {
            SetupAddSucceeds();

            var result = await _handler.Handle(
                BuildCommandWithPoint(new Address("Ukraine", "Lviv Oblast", "Lviv", "Svobody Ave 1", "79000")),
                CancellationToken.None);

            Assert.True(result.IsSuccess);
            _addressService.Verify(
                s => s.GetAddressAsync(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenMapIsDownAndAddressIncomplete_FailsWithValidationErrorBeforeTransaction()
        {
            _addressService
                .Setup(s => s.GetAddressAsync(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Application.Exceptions.GeocodingUnavailableException("down"));

            var result = await _handler.Handle(
                BuildCommandWithPoint(new Address("United States", "", "", "", "")), CancellationToken.None);

            var fail = Assert.IsType<Fail>(result);
            Assert.Equal(Core.Enums.ErrorStatuses.ValidationError, fail.Status);
            Assert.Contains("complete it manually", fail.Message);
            _unitOfWork.Verify(u => u.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>()), Times.Never);
            _hotels.Verify(r => r.Add(It.IsAny<Hotel>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Handle_WhenMapFindsNothing_ReportsMissingFields()
        {
            _addressService
                .Setup(s => s.GetAddressAsync(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((GeocodedAddress?)null);

            var result = await _handler.Handle(
                BuildCommandWithPoint(new Address("", "", "", "", "")), CancellationToken.None);

            var fail = Assert.IsType<Fail>(result);
            Assert.Contains("Country", fail.Message);
        }
    }
}
