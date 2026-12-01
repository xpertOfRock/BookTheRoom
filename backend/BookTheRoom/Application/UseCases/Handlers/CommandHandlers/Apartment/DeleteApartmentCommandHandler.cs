using Application.Caching;
using Application.UseCases.Commands.Apartment;

namespace Application.UseCases.Handlers.CommandHandlers.Apartment
{
    public class DeleteApartmentCommandHandler(IUnitOfWork unitOfWork, ICacheService cache, IPhotoService photoService)
        : ICommandHandler<DeleteApartmentCommand, IResult>
    {
        public async Task<IResult> Handle(DeleteApartmentCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Throws EntityNotFoundException if the apartment does not exist.
                var apartment = await unitOfWork.Apartments.GetById(command.Id, cancellationToken);

                // The repository also verifies that the user owns the apartment.
                var result = await unitOfWork.Apartments.Delete(command.Id, command.UserId, cancellationToken);

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                await cache.RemoveAsync(CacheKeys.Apartment(command.Id), cancellationToken);

                await photoService.DeletePhotosAsync(apartment.Images);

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
