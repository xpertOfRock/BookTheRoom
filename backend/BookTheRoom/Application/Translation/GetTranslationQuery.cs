using Application.UseCases.Queries.Apartment;
using Application.UseCases.Queries.Hotel;
using Application.UseCases.Queries.Room;

namespace Application.Translation
{
    public enum TranslatableKind { Hotel, Room, Apartment }

    /// <summary>
    /// The texts of a hotel, a room or an apartment in the given language. Only texts stored in the database can be
    /// translated, so the endpoint can't be used as a free translator for anything else.
    /// </summary>
    /// <param name="Number">The room number, for a room only (Id is then the hotel).</param>
    public sealed record GetTranslationQuery(TranslatableKind Kind, int Id, int? Number, string Language) : IQuery<PropertyTranslation>;

    /// <param name="Name">The room name or the apartment title; null for a hotel, whose name is never translated.</param>
    /// <param name="IsTranslated">False if the texts are already in the requested language: the site shows them as they are.</param>
    public sealed record PropertyTranslation(string Language, bool IsTranslated, string? SourceLanguage, string? Name, string Description);

    public class GetTranslationQueryValidator : AbstractValidator<GetTranslationQuery>
    {
        public GetTranslationQueryValidator()
        {
            RuleFor(q => q.Language).Must(SiteLanguages.IsSupported).WithMessage($"Language must be one of: {string.Join(", ", SiteLanguages.All)}.");
            RuleFor(q => q.Id).GreaterThan(0);
            RuleFor(q => q.Number).NotNull().GreaterThan(0).When(q => q.Kind == TranslatableKind.Room);
        }
    }

    public class GetTranslationQueryHandler(ISender sender, ITranslationService translator) : IQueryHandler<GetTranslationQuery, PropertyTranslation>
    {
        public async Task<PropertyTranslation> Handle(GetTranslationQuery request, CancellationToken token)
        {
            // The same queries as the pages use: the entity is usually in the cache already.
            var (name, description) = request.Kind switch
            {
                TranslatableKind.Hotel => (null, (await sender.Send(new GetHotelQuery(request.Id), token)).Description),
                TranslatableKind.Room => await RoomTexts(request.Id, request.Number!.Value, token),
                TranslatableKind.Apartment => await ApartmentTexts(request.Id, token),
                _ => throw new ArgumentOutOfRangeException(nameof(request), request.Kind, null)
            };

            var translatedDescription = await translator.TranslateAsync(description ?? string.Empty, request.Language, token);

            // Room names come from a list (see RoomNames); apartment titles are whole phrases and go to the translator.
            string? translatedName;
            var nameIsTranslated = false;
            if (request.Kind == TranslatableKind.Room)
            {
                var fromList = RoomNames.Translate(name, request.Language);
                translatedName = fromList ?? name;
                nameIsTranslated = fromList is not null;
            }
            else if (name is null) translatedName = null;
            else
            {
                var title = await translator.TranslateAsync(name, request.Language, token);
                translatedName = title.Text;
                nameIsTranslated = title.IsTranslated;
            }

            return new PropertyTranslation(
                request.Language,
                translatedDescription.IsTranslated || nameIsTranslated,
                translatedDescription.SourceLanguage,
                translatedName,
                translatedDescription.Text);
        }

        private async Task<(string?, string?)> RoomTexts(int hotelId, int number, CancellationToken token)
        {
            var room = await sender.Send(new GetRoomQuery(hotelId, number), token);
            return (room.Name, room.Description);
        }

        private async Task<(string?, string?)> ApartmentTexts(int id, CancellationToken token)
        {
            var apartment = await sender.Send(new GetApartmentQuery(id), token);
            return (apartment.Title, apartment.Description);
        }
    }
}
