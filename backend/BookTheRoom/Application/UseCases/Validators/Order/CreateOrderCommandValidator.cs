using Application.UseCases.Commands.Order;

namespace Application.UseCases.Validators.Order
{
    public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
    {
        public CreateOrderCommandValidator()
        {
            // Required by the booking overlap constraint: tstzrange(CheckIn, CheckOut) must be valid.
            RuleFor(x => x.Request.CheckOut)
                .GreaterThan(x => x.Request.CheckIn)
                    .WithMessage("CheckOut must be later than CheckIn.");

            RuleFor(x => x.Request.CheckIn)
                .Must(checkIn => checkIn.UtcDateTime.Date >= DateTime.UtcNow.Date)
                    .WithMessage("CheckIn can't be in the past.");

            RuleFor(x => x.Request.Number)
                .NotEmpty()
                    .WithMessage("Phone number is required.");

            RuleFor(x => x.Request.Email)
                .EmailAddress()
                    .WithMessage("Email must be valid")
                .NotEmpty()
                    .WithMessage("Email number is required.");

            RuleFor(x => x.Request.FirstName)
                .NotEmpty()
                    .WithMessage("First name is required.");

            RuleFor(x => x.Request.LastName)
                .NotEmpty()
                    .WithMessage("Last name is required.");

            RuleFor(x => x.Request.NonceFromClient)
                .NotEmpty()
                    .WithMessage("NonceString with encoded credit card and order data is required.");

            RuleFor(x => x.Request.MealsIncluded)
                 .NotNull()
                    .WithMessage("MealsIncluded can be either TRUE or FALSE");

            RuleFor(x => x.Request.MinibarIncluded)
                 .NotNull()
                    .WithMessage("MinibarIncluded can be either TRUE or FALSE");

            // UserId is intentionally not required: guests can book and pay without an account
            // (the endpoint is [AllowAnonymous] and Order.UserId is nullable).

            RuleFor(x => x.Number)
                .NotEmpty()
                    .WithMessage("Room number is required.");

            RuleFor(x => x.HotelId)
                .NotEmpty()
                    .WithMessage("HotelId is required.");
        }
    }
}
