using Application.UseCases.Commands.Hotel;

namespace Application.UseCases.Validators.Hotel
{
    public sealed class UpdateHotelCommandValidator : AbstractValidator<UpdateHotelCommand>
    {
        public UpdateHotelCommandValidator()
        {
            RuleFor(c => c.Request.Name)
                .NotEmpty()
                    .WithMessage("The hotel name cannot be empty.")
                .MaximumLength(100)
                    .WithMessage("The hotel name must not exceed 100 characters.");

            RuleFor(c => c.Request.Description)
                .NotEmpty()
                    .WithMessage("The description cannot be empty.")
                .MaximumLength(2000)
                    .WithMessage("The description must not exceed 2000 characters.");

            RuleFor(c => c.Request.Rating)
                .InclusiveBetween(1, 5)
                    .WithMessage("The rating must be between 1 and 5.");

            this.AddCoordinatesRules(c => c.Request.Latitude, c => c.Request.Longitude);

            RuleFor(c => c.Request.Services)
                .NotNull()
                    .WithMessage("The list of services is required (it may be empty).")
                .Must(s => s == null || s.Count <= Enum.GetValues<HotelService>().Length)
                    .WithMessage("Too many services.");

            RuleForEach(c => c.Request.Services).SetValidator(new HotelServiceItemValidator());

            RuleFor(x => x.Request.Images)
                .Must(images => images == null || images.Count <= 20)
                    .WithMessage("You can upload up to 20 images.")
                .When(x => x.Request.Images != null)
                .ForEach(image => image.Must(img => Uri.IsWellFormedUriString(img, UriKind.Absolute))
                    .WithMessage("Each image URL must be a valid URL."));
        }
    }
}
