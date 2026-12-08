using Application.UseCases.Commands.Order;
using Application.UseCases.Validators.Order;
using Core.Contracts;
using Core.Enums;

namespace Tests.ApplicationTests.Validators
{
    // Unit tests for CreateOrderCommandValidator.
    public class CreateOrderCommandValidatorTests
    {
        private readonly CreateOrderCommandValidator _validator = new();

        private static CreateOrderCommand ValidCommand() =>
            new CreateOrderCommand(
                hotelId: 1,
                number: 101,
                userId: "user-001",
                request: new CreateOrderRequest(
                    NonceFromClient: "nonce-123",
                    Email: "guest@example.com",
                    Number: "+380000000000",
                    FirstName: "John",
                    LastName: "Doe",
                    CheckIn: DateTimeOffset.UtcNow.AddDays(1),
                    CheckOut: DateTimeOffset.UtcNow.AddDays(4)));

        [Fact]
        public void Validate_WithValidCommand_Passes()
        {
            var result = _validator.Validate(ValidCommand());
            Assert.True(result.IsValid);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void Validate_WithEmptyPhone_Fails(string? phone)
        {
            var cmd = new CreateOrderCommand(1, 101, "user-001",
                new CreateOrderRequest("nonce", "a@b.com", phone!,
                    "John", "Doe",
                    DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2)));

            var result = _validator.Validate(cmd);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName.Contains("Number"));
        }

        [Theory]
        [InlineData("not-an-email")]
        [InlineData("")]
        public void Validate_WithInvalidEmail_Fails(string email)
        {
            var cmd = new CreateOrderCommand(1, 101, "user-001",
                new CreateOrderRequest("nonce", email, "+380000000000",
                    "John", "Doe",
                    DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2)));

            var result = _validator.Validate(cmd);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName.Contains("Email"));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void Validate_WithEmptyFirstName_Fails(string? firstName)
        {
            var cmd = new CreateOrderCommand(1, 101, "user-001",
                new CreateOrderRequest("nonce", "a@b.com", "+380000000000",
                    firstName!, "Doe",
                    DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2)));

            var result = _validator.Validate(cmd);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName.Contains("FirstName"));
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public void Validate_WithEmptyNonce_Fails(string? nonce)
        {
            var cmd = new CreateOrderCommand(1, 101, "user-001",
                new CreateOrderRequest(nonce!, "a@b.com", "+380000000000",
                    "John", "Doe",
                    DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2)));

            var result = _validator.Validate(cmd);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName.Contains("NonceFromClient"));
        }

        [Fact]
        public void Validate_GuestOrderWithoutUserId_Passes()
        {
            // Guests can book without an account: the controller passes userId = null.
            var cmd = new CreateOrderCommand(1, 101, null,
                new CreateOrderRequest("nonce", "a@b.com", "+380000000000",
                    "John", "Doe",
                    DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2)));

            var result = _validator.Validate(cmd);

            Assert.True(result.IsValid);
        }

        [Fact]
        public void Validate_WithZeroHotelId_Fails()
        {
            var cmd = new CreateOrderCommand(0, 101, "user-001",
                new CreateOrderRequest("nonce", "a@b.com", "+380000000000",
                    "John", "Doe",
                    DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2)));

            var result = _validator.Validate(cmd);
            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == "HotelId");
        }

        [Theory]
        [InlineData(0)]   // check-out equals check-in
        [InlineData(-1)]  // check-out before check-in
        public void Validate_WhenCheckOutIsNotAfterCheckIn_Fails(int nights)
        {
            var checkIn = DateTimeOffset.UtcNow.AddDays(3);
            var cmd = new CreateOrderCommand(1, 101, "user-001",
                new CreateOrderRequest("nonce", "a@b.com", "+380000000000",
                    "John", "Doe", checkIn, checkIn.AddDays(nights)));

            var result = _validator.Validate(cmd);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == "Request.CheckOut");
        }

        [Fact]
        public void Validate_WhenCheckInIsInThePast_Fails()
        {
            var cmd = new CreateOrderCommand(1, 101, "user-001",
                new CreateOrderRequest("nonce", "a@b.com", "+380000000000",
                    "John", "Doe",
                    DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(1)));

            var result = _validator.Validate(cmd);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == "Request.CheckIn");
        }

        [Fact]
        public void Validate_WhenAnExtraIsChosenTwice_Fails()
        {
            var cmd = ValidCommand();
            cmd.Request = cmd.Request with { Extras = [HotelService.Breakfast, HotelService.Breakfast] };

            var result = _validator.Validate(cmd);

            Assert.False(result.IsValid);
            Assert.Contains(result.Errors, e => e.PropertyName == "Request.Extras");
        }

        [Fact]
        public void Validate_WhenAnExtraIsUnknown_Fails()
        {
            var cmd = ValidCommand();
            cmd.Request = cmd.Request with { Extras = [(HotelService)999] };

            Assert.False(_validator.Validate(cmd).IsValid);
        }

        [Fact]
        public void Validate_WithExtras_Passes()
        {
            var cmd = ValidCommand();
            cmd.Request = cmd.Request with { Extras = [HotelService.Breakfast, HotelService.Parking] };

            Assert.True(_validator.Validate(cmd).IsValid);
        }
    }
}
