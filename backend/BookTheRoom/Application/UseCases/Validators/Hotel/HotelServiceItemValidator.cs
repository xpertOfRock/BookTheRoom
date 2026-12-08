namespace Application.UseCases.Validators.Hotel
{
    public sealed class HotelServiceItemValidator : AbstractValidator<HotelServiceItem>
    {
        // "Free or for a small extra charge": a larger price is most likely a typo.
        public const decimal MaxPrice = 500;

        public HotelServiceItemValidator()
        {
            RuleFor(s => s.Type)
                .IsInEnum()
                    .WithMessage("Unknown service.");

            RuleFor(s => s.Price)
                .InclusiveBetween(0, MaxPrice)
                    .WithMessage($"The price of a service must be between 0 and {MaxPrice}.");

            RuleFor(s => s.Description)
                .MaximumLength(150)
                    .WithMessage("The description of a service must not exceed 150 characters.");
        }
    }
}
