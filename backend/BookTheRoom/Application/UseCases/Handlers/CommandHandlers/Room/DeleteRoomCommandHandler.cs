using Application.Caching;
using Application.UseCases.Commands.Room;

namespace Application.UseCases.Handlers.CommandHandlers.Room
{
    public class DeleteRoomCommandHandler(IUnitOfWork unitOfWork, ICacheService cache, IPhotoService photoService)
        : ICommandHandler<DeleteRoomCommand, IResult>
    {
        public async Task<IResult> Handle(DeleteRoomCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Throws EntityNotFoundException if the room does not exist.
                var room = (await unitOfWork.Rooms.GetById(command.HotelId, command.Number, cancellationToken))!;

                // Guests with upcoming or current stays in this room would lose their booking.
                var activeBookings = await unitOfWork.Orders.CountActiveBookings(command.HotelId, command.Number, cancellationToken);
                if (activeBookings > 0)
                {
                    await unitOfWork.RollbackAsync();
                    return new Fail(
                        $"Room №{command.Number} has {activeBookings} active booking{(activeBookings == 1 ? "" : "s")} " +
                        "(upcoming, current or awaiting payment). It can be deleted after they are completed or cancelled.",
                        ErrorStatuses.ConflictError);
                }

                var result = await unitOfWork.Rooms.Delete(command.HotelId, command.Number, cancellationToken);

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                await cache.RemoveAsync(CacheKeys.Room(command.HotelId, command.Number), cancellationToken);
                await cache.RemoveAsync(CacheKeys.Hotel(command.HotelId), cancellationToken);

                await photoService.DeletePhotosAsync(room.Images);

                return result;
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the room.", ex);
            }
        }
    }
}
