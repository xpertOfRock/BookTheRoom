namespace Application.Interfaces
{
    public interface IOrderStatusUpdaterService
    {
        Task UpdateOrderStatus(CancellationToken token = default);
    }
}
