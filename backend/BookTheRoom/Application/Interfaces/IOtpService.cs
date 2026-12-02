namespace Application.Interfaces
{
    /// <summary>
    /// One-time codes (OTP) for flows like password reset. The caller decides how the code is
    /// delivered (e-mail) and what the key is (e.g. "password-reset:{normalizedEmail}").
    /// </summary>
    public interface IOtpService
    {
        /// <summary>Creates a new code for the key, unless one was issued less than the cooldown ago.</summary>
        Task<OtpIssueResult> IssueAsync(string key, CancellationToken token = default);

        /// <summary>Checks the code. A valid code is consumed and cannot be used again.</summary>
        Task<OtpVerifyResult> VerifyAsync(string key, string code, CancellationToken token = default);
    }

    public record OtpIssueResult(bool IsIssued, string? Code, int RetryAfterSeconds)
    {
        public static OtpIssueResult Issued(string code) => new(true, code, 0);
        public static OtpIssueResult Cooldown(int retryAfterSeconds) => new(false, null, retryAfterSeconds);
    }

    public enum OtpVerifyStatus
    {
        Valid,
        Invalid,
        Expired,
        TooManyAttempts
    }

    public record OtpVerifyResult(OtpVerifyStatus Status, int AttemptsLeft = 0)
    {
        public bool IsValid => Status == OtpVerifyStatus.Valid;
    }
}
