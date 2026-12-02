namespace Api.Contracts.Account
{
    public record ForgotPasswordRequest(string Email);

    public record VerifyResetCodeRequest(string Email, string Code);

    public record ResetPasswordRequest(string Email, string ResetToken, string NewPassword);
}
