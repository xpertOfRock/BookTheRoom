using Application.Caching;
using Application.UseCases.Commands.Apartment;

namespace Application.UseCases.Handlers.CommandHandlers.Apartment
{
    public class UpdateUserDataInUserApartmentsCommandHandler(IUnitOfWork unitOfWork, ICacheService cache)
        : ICommandHandler<UpdateUserDataInUserApartmentsCommand, IResult>
    {
        public async Task<IResult> Handle(UpdateUserDataInUserApartmentsCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                var updatedIds = await unitOfWork.Apartments.UpdateUserDataInUserApartments(command.UserId, command.Request, cancellationToken);

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                foreach (var apartmentId in updatedIds)
                {
                    await cache.RemoveAsync(CacheKeys.Apartment(apartmentId), cancellationToken);
                }

                string message = updatedIds.Count == 0
                    ? "There are no apartments to update."
                    : $"{updatedIds.Count} apartment(-s) updated.";

                return new Success(message);
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the apartment(-s).", ex);
            }
        }
    }
}
