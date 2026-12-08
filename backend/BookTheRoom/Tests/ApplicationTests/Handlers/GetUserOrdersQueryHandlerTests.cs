using Application.Interfaces;
using Application.UseCases.Handlers.QueryHandlers.Order;
using Application.UseCases.Queries.Order;
using Core.Contracts;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;

namespace Tests.ApplicationTests.Handlers
{
    public class GetUserOrdersQueryHandlerTests
    {
        [Fact]
        public async Task Handle_ListsPaidExtrasAndTheFacilitiesIncludedInThePrice()
        {
            var hotel = new Hotel
            {
                Id = 1, Name = "Hotel", Description = "d", Rating = 5,
                Address = new Address("Ukraine", "Kyiv", "Kyiv", "Main St 1", "01001"),
                Services =
                [
                    new Service { Type = HotelService.Restaurant, Price = 0 },
                    new Service { Type = HotelService.FreeWifi, Price = 0 },
                    new Service { Type = HotelService.Breakfast, Price = 20 },
                    new Service { Type = HotelService.Spa, Price = 30 },
                ]
            };
            var room = new Room { HotelId = 1, Number = 101, Name = "Room", Description = "d", Price = 100 };
            var order = new Order
            {
                Id = 7, HotelId = 1, RoomNumber = 101, FirstName = "A", LastName = "B", OverallPrice = 375,
                Extras = [new OrderExtra { Type = HotelService.Breakfast, Price = 60 }]
            };

            var orders = new Mock<IOrderRepository>();
            orders.Setup(o => o.GetAllUserOrders("user", It.IsAny<GetOrdersRequest>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new Dictionary<Order, (Hotel, Room)> { [order] = (hotel, room) });
            var unitOfWork = new Mock<IUnitOfWork>();
            unitOfWork.Setup(u => u.Orders).Returns(orders.Object);

            var result = await new GetUserOrdersQueryHandler(unitOfWork.Object)
                .Handle(new GetUserOrdersQuery("user", new GetOrdersRequest(null, null, null)), CancellationToken.None);

            var dto = Assert.Single(result);
            Assert.Equal([HotelService.Breakfast], dto.Extras.Select(e => e.Type));
            // Only the free facilities, in the order of the enum; the paid Spa that wasn't taken is not listed.
            Assert.Equal([HotelService.FreeWifi, HotelService.Restaurant], dto.Included);
        }
    }
}
