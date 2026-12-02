namespace Application.UseCases.Validators.Hotel
{
    internal static class CoordinatesRules
    {
        // Latitude and longitude come as a pair and must be valid WGS84 values.
        public static void AddCoordinatesRules<T>(
            this AbstractValidator<T> validator,
            Func<T, double?> latitude,
            Func<T, double?> longitude)
        {
            validator.RuleFor(x => latitude(x))
                .InclusiveBetween(-90, 90)
                    .WithMessage("Latitude must be between -90 and 90.")
                .OverridePropertyName("Latitude");

            validator.RuleFor(x => longitude(x))
                .InclusiveBetween(-180, 180)
                    .WithMessage("Longitude must be between -180 and 180.")
                .OverridePropertyName("Longitude");

            validator.RuleFor(x => x)
                .Must(x => latitude(x).HasValue == longitude(x).HasValue)
                    .WithMessage("Latitude and longitude must be set together.")
                .OverridePropertyName("Coordinates");
        }
    }
}
