using Application.Caching;
using Application.UseCases.Commands.Hotel;

namespace Application.UseCases.Handlers.CommandHandlers.Hotel
{
    public class CreateHotelCommandHandler(IUnitOfWork unitOfWork, IAddressService addressService, ICacheService cache)
        : ICommandHandler<CreateHotelCommand, IResult>
    {
        public async Task<IResult> Handle(CreateHotelCommand command, CancellationToken cancellationToken)
        {
            // External call, so it runs before the transaction is opened.
            var address = await HotelAddressResolver.ResolveAsync(
                addressService, command.Address, command.Latitude, command.Longitude, cancellationToken);

            if (!address.IsValid) return new Fail(address.Error!, ErrorStatuses.ValidationError);

            await unitOfWork.BeginTransactionAsync();

            try
            {
                var result = await unitOfWork.Hotels.Add
                (
                    new Core.Entities.Hotel
                    {
                        Name = command.Name,
                        Description = command.Description,
                        Rating = command.Rating,
                        // HotelId is set by EF when the hotel is saved.
                        Services = HotelServiceItem.ToEntities(0, command.Services),
                        Address = address.Address!,
                        Latitude = command.Latitude,
                        Longitude = command.Longitude,
                        Images = command.Images,
                        Comments = new List<Core.Entities.Comment>()
                    }
                );

                if (!result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result;
                }

                await unitOfWork.SaveChangesAsync();

                await unitOfWork.CommitAsync();

                // The hotel may be the first one in its country.
                await cache.RemoveAsync(CacheKeys.HotelCountries, cancellationToken);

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
