using Application.Caching;
using Application.UseCases.Commands.Apartment;

namespace Application.UseCases.Handlers.CommandHandlers.Apartment
{
    class UpdateApartmentCommandHandler(IUnitOfWork unitOfWork, ICacheService cache, IPhotoService photoService)
        : ICommandHandler<UpdateApartmentCommand, IResult>
    {
        public async Task<IResult> Handle(UpdateApartmentCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Throws EntityNotFoundException if the apartment does not exist.
                var apartment = await unitOfWork.Apartments.GetById(command.Id, cancellationToken);

                // The repository also verifies that the user owns the apartment.
                var result = await unitOfWork.Apartments.Update(command.Id, command.UserId, command.Request, cancellationToken);

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // After commit: invalidate the cache and remove replaced images.
                await cache.RemoveAsync(CacheKeys.Apartment(command.Id), cancellationToken);

                if (command.Request.Images is { Count: > 0 })
                {
                    await photoService.DeletePhotosAsync(apartment.Images);
                }

                return result;
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the apartment.", ex);
            }
        }
    }
}
