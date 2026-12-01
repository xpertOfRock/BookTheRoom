using Application.Caching;
using Application.UseCases.Commands.Hotel;

namespace Application.UseCases.Handlers.CommandHandlers.Hotel
{
    public class DeleteHotelCommandHandler(IUnitOfWork unitOfWork, ICacheService cache, IPhotoService photoService)
        : ICommandHandler<DeleteHotelCommand, IResult>
    {
        public async Task<IResult> Handle(DeleteHotelCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Throws EntityNotFoundException if the hotel does not exist.
                var hotel = (await unitOfWork.Hotels.GetById(command.Id, cancellationToken))!;

                var result = await unitOfWork.Hotels.Delete(command.Id, cancellationToken);

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // After commit: invalidate the hotel and its rooms, then clean up images.
                await cache.RemoveAsync(CacheKeys.Hotel(command.Id), cancellationToken);

                foreach (var room in hotel.Rooms ?? new List<Core.Entities.Room>())
                {
                    await cache.RemoveAsync(CacheKeys.Room(command.Id, room.Number), cancellationToken);
                }

                await photoService.DeletePhotosAsync(hotel.Images);

                return result;
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the hotel.", ex);
            }
        }
    }
}
