using Application.UseCases.Queries.Room;

namespace Application.UseCases.Handlers.QueryHandlers.Room
{
    public class GetHotelRoomsQueryHandler(IUnitOfWork unitOfWork, IValidator<GetHotelRoomsQuery> validator) : IQueryHandler<GetHotelRoomsQuery, List<Core.Entities.Room>>
    {
        public async Task<List<Core.Entities.Room>> Handle(GetHotelRoomsQuery query, CancellationToken cancellationToken)
        {
            var validationResult = await validator.ValidateAsync(query, cancellationToken);

            if (!validationResult.IsValid)
            {
                throw new ValidationException(validationResult.Errors);
            }

            var hotelRooms = await unitOfWork.Rooms.GetAll(query.HotelId, query.Request, cancellationToken);

            // Availability uses the same rule as booking itself (and the DB exclusion constraint):
            // same hotel, a status that holds the room, overlapping [CheckIn, CheckOut) ranges.
            var bookedRoomNumbers = await unitOfWork.Orders.GetBookedRoomNumbers(
                query.HotelId,
                ToUtc(query.CheckIn!.Value),
                ToUtc(query.CheckOut!.Value),
                cancellationToken);

            if (bookedRoomNumbers.Count == 0) return hotelRooms;

            var booked = bookedRoomNumbers.ToHashSet();

            return hotelRooms.Where(r => !booked.Contains(r.Number)).ToList();
        }

        // Dates from the query string arrive as DateTimeKind.Unspecified; treat them as UTC.
        private static DateTimeOffset ToUtc(DateTime value) =>
            new(value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
                : value.ToUniversalTime());
    }
}
