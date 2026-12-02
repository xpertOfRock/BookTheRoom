namespace Application.DTOs.Auth
{
    public record AuthTokens(string Token, string RefreshToken);

    public record AuthResponse(AuthTokens Tokens, UserDTO User);

    public record RegisterUserModel
    (
        string FirstName,
        string LastName,
        string Password,
        string Email,
        string Username,
        string PhoneNumber,
        DateOnly BirthDate
    );

    // Image is passed as a stream so that the Application layer does not depend on ASP.NET (IFormFile).
    public record UpdateProfileModel
    (
        string Email,
        string PhoneNumber,
        string FirstName,
        string LastName,
        Stream? Image,
        string? ImageFileName
    );

    // ResendAfterSeconds tells the UI when the "Send again" button can be enabled.
    public record PasswordResetRequested(int ResendAfterSeconds);

    public enum AuthErrorType
    {
        Validation,
        NotFound,
        Unauthorized,
        TooManyRequests
    }

    // Result of an auth operation: either a value or an error the controller maps to an HTTP status.
    public sealed class AuthResult<T>
    {
        public bool IsSuccess { get; }
        public T? Value { get; }
        public string? Error { get; }
        public AuthErrorType ErrorType { get; }
        public IReadOnlyList<string> Errors { get; }

        // Extra data for some failures (e.g. seconds until a new code can be requested, attempts left).
        public int? RetryAfterSeconds { get; private init; }
        public int? AttemptsLeft { get; private init; }

        private AuthResult(bool isSuccess, T? value, string? error, AuthErrorType errorType, IReadOnlyList<string>? errors)
        {
            IsSuccess = isSuccess;
            Value = value;
            Error = error;
            ErrorType = errorType;
            Errors = errors ?? Array.Empty<string>();
        }

        public static AuthResult<T> Success(T value) => new(true, value, null, default, null);

        public static AuthResult<T> Failure(string error, AuthErrorType type = AuthErrorType.Validation, IReadOnlyList<string>? errors = null)
            => new(false, default, error, type, errors);

        public AuthResult<T> WithRetryAfter(int seconds) => new(IsSuccess, Value, Error, ErrorType, Errors) { RetryAfterSeconds = seconds, AttemptsLeft = AttemptsLeft };

        public AuthResult<T> WithAttemptsLeft(int attempts) => new(IsSuccess, Value, Error, ErrorType, Errors) { RetryAfterSeconds = RetryAfterSeconds, AttemptsLeft = attempts };
    }
}
