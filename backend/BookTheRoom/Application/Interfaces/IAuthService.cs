using Application.DTOs;
using Application.DTOs.Auth;

namespace Application.Interfaces
{
    public interface IAuthService
    {
        Task<AuthResult<AuthResponse>> LoginAsync(string emailOrUsername, string password, CancellationToken token = default);
        Task<AuthResult<AuthResponse>> RegisterAsync(RegisterUserModel model, CancellationToken token = default);
        Task<AuthResult<AuthTokens>> RefreshTokenAsync(string? accessToken, string? refreshToken, CancellationToken token = default);
        Task LogoutAsync(string userId, CancellationToken token = default);
        Task<UserDTO?> GetUserByIdAsync(string userId, CancellationToken token = default);
        Task<AuthResult<UserDTO>> UpdateProfileAsync(string userId, UpdateProfileModel model, CancellationToken token = default);

        // Password reset with a one-time code sent by e-mail:
        // 1) request a code, 2) exchange the code for a reset token, 3) set a new password.
        Task<AuthResult<PasswordResetRequested>> RequestPasswordResetAsync(string email, CancellationToken token = default);
        Task<AuthResult<string>> VerifyPasswordResetCodeAsync(string email, string code, CancellationToken token = default);
        Task<AuthResult<bool>> ResetPasswordAsync(string email, string resetToken, string newPassword, CancellationToken token = default);
    }
}
