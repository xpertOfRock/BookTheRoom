using Application.Caching;
using Application.UseCases.Commands.Comment;

namespace Application.UseCases.Handlers.CommandHandlers.Comment
{
    public class CreateCommentCommandHandler(IUnitOfWork unitOfWork, ICacheService cache) : ICommandHandler<CreateCommentCommand, IResult>
    {
        public async Task<IResult> Handle(CreateCommentCommand request, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                var comment = new Core.Entities.Comment
                {
                    UserId = request.UserId,
                    Username = request.Username,
                    Description = request.Description,
                    UserScore = request.UserScore,
                    HotelId = request.PropertyType == PropertyType.Hotel ? request.PropertyId : null,
                    ApartmentId = request.PropertyType == PropertyType.Apartment ? request.PropertyId : null,
                    CreatedAt = request.CreatedAt,
                    UpdatedAt = request.UpdatedAt
                };

                var result = await unitOfWork.Comments.Add(comment, cancellationToken);

                // Check the result BEFORE committing: after a commit there is nothing to roll back.
                if (result is null || !result.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return result ?? new Fail("Failed to add a new entity 'Comment'.");
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                // The cached hotel/apartment contains its comments: drop it so the next read is fresh.
                var key = request.PropertyType == PropertyType.Hotel
                    ? CacheKeys.Hotel(request.PropertyId)
                    : CacheKeys.Apartment(request.PropertyId);

                await cache.RemoveAsync(key, cancellationToken);

                return result;
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the comment.", ex);
            }
        }
    }
}
