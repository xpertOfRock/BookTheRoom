namespace Application.DTOs
{
    // Public representation of a user. Never return the Identity user entity directly:
    // it exposes PasswordHash, SecurityStamp and other internals.
    public record UserDTO
    (
        string Id,
        string? UserName,
        string? Email,
        string? PhoneNumber,
        string FirstName,
        string LastName,
        string? Image,
        string Role,
        DateOnly BirthDate,
        DateTimeOffset RegisteredAt
    );
}
