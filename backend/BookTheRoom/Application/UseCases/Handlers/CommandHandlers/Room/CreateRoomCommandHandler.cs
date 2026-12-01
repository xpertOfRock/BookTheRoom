using Application.Caching;
using Application.UseCases.Commands.Room;

namespace Application.UseCases.Handlers.CommandHandlers.Room
{
    public class CreateRoomCommandHandler(IUnitOfWork unitOfWork, ICacheService cache) : ICommandHandler<CreateRoomCommand, IResult>
    {
        public async Task<IResult> Handle(CreateRoomCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                var addResult = await unitOfWork.Rooms.Add(
                    new Core.Entities.Room
                    {
                        Name = command.Name,
                        Description = command.Description,
                        Number = command.Number,
                        Price = command.Price,
                        Category = command.Category,
                        HotelId = command.HotelId,
                        Images = command.Images
                    },
                    cancellationToken
                );

                if (!addResult.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return new Fail("Could not add room to the list of hotel rooms.");
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // The cached hotel contains its list of rooms.
                await cache.RemoveAsync(CacheKeys.Hotel(command.HotelId), cancellationToken);

                return new Success("Room was successfully added to the list of hotel rooms.");
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the room.", ex);
            }
        }
    }
}
