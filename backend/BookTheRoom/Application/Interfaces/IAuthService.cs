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
    }
}
