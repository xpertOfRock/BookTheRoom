using Application.Caching;
using Application.UseCases.Commands.Hotel;

namespace Application.UseCases.Handlers.CommandHandlers.Hotel
{
    public class UpdateHotelCommandHandler(
        IUnitOfWork unitOfWork,
        ICacheService cache,
        IPhotoService photoService,
        IAddressService addressService)
        : ICommandHandler<UpdateHotelCommand, IResult>
    {
        public async Task<IResult> Handle(UpdateHotelCommand command, CancellationToken cancellationToken)
        {
            // External call, so it runs before the transaction is opened.
            var address = await HotelAddressResolver.ResolveAsync(
                addressService, command.Request.Address, command.Request.Latitude, command.Request.Longitude, cancellationToken);

            if (!address.IsValid) return new Fail(address.Error!, ErrorStatuses.ValidationError);

            var request = command.Request with { Address = address.Address! };

            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Throws EntityNotFoundException if the hotel does not exist.
                var hotel = (await unitOfWork.Hotels.GetById(command.Id, cancellationToken))!;

                var result = await unitOfWork.Hotels.Update(command.Id, request, cancellationToken);

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // Side effects outside the database run only after a successful commit,
                // so a failed update never leaves the hotel pointing to deleted images.
                await cache.RemoveAsync(CacheKeys.Hotel(command.Id), cancellationToken);
                await cache.RemoveAsync(CacheKeys.HotelCountries, cancellationToken);

                if (command.Request.Images is { Count: > 0 })
                {
                    await photoService.DeletePhotosAsync(hotel.Images);
                }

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
