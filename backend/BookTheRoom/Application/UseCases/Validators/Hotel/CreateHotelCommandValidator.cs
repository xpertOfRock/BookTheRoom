using Application.UseCases.Commands.Hotel;
using Application.UseCases.Validators.Address;

namespace Application.UseCases.Validators.Hotel
{
    public sealed class CreateHotelCommandValidator : AbstractValidator<CreateHotelCommand>
    {
        public CreateHotelCommandValidator()
        {
            RuleFor(c => c.Name)
                .NotEmpty()
                    .WithMessage("The hotel name cannot be empty.")
                .MaximumLength(100)
                    .WithMessage("The hotel name must not exceed 100 characters.");

            RuleFor(c => c.Description)
                .NotEmpty()
                    .WithMessage("The description cannot be empty.")
                .MaximumLength(2000)
                    .WithMessage("The description must not exceed 2000 characters.");

            RuleFor(c => c.Rating)
                .InclusiveBetween(1, 5)
                .WithMessage("The rating must be between 1 and 5.");

            // With coordinates, missing address fields are filled from the map by the handler (and validated there).
            RuleFor(c => c.Address)
                .NotNull()
                    .WithMessage("The address is required.")
                .SetValidator(new AddressValidator())
                .When(c => c.Latitude is null || c.Longitude is null);

            this.AddCoordinatesRules(c => c.Latitude, c => c.Longitude);

            RuleFor(c => c.Services)
                .Must(s => s.Count <= Enum.GetValues<HotelService>().Length)
                    .WithMessage("Too many services.");

            RuleForEach(c => c.Services).SetValidator(new HotelServiceItemValidator());

            RuleFor(x => x.Images)
                .NotNull()
                    .WithMessage("Images are required.")
                .Must(images => images!.Count <= 20)               
                    .WithMessage("You can upload up to 20 images.")
                .ForEach(image => image.Must(img => Uri.IsWellFormedUriString(img, UriKind.Absolute))
                    .WithMessage("Each image URL must be a valid URL."));
        }
    }   
}
