namespace Infrastructure.Data.BackgroundServices.Services
{
    public class OrderStatusUpdaterService(IUnitOfWork unitOfWork) : IOrderStatusUpdaterService
    {
        public async Task UpdateOrderStatus(CancellationToken token = default)
        {
            var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);

            await unitOfWork.Orders.RefreshStatuses(today, token);
        }
    }
}
