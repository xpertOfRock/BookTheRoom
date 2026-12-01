using Application.Caching;
using Application.UseCases.Commands.Room;

namespace Application.UseCases.Handlers.CommandHandlers.Room
{
    public class UpdateRoomCommandHandler(IUnitOfWork unitOfWork, ICacheService cache, IPhotoService photoService)
        : ICommandHandler<UpdateRoomCommand, IResult>
    {
        public async Task<IResult> Handle(UpdateRoomCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Throws EntityNotFoundException if the room does not exist.
                var room = (await unitOfWork.Rooms.GetById(command.HotelId, command.Number, cancellationToken))!;

                var result = await unitOfWork.Rooms.Update(command.HotelId, command.Number, command.Request, cancellationToken);

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // After commit: invalidate cached copies and remove replaced images.
                await cache.RemoveAsync(CacheKeys.Room(command.HotelId, command.Number), cancellationToken);
                await cache.RemoveAsync(CacheKeys.Hotel(command.HotelId), cancellationToken);

                if (command.Request.Images is { Count: > 0 })
                {
                    await photoService.DeletePhotosAsync(room.Images);
                }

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
