using Application.DTOs;
using Application.DTOs.Auth;
using Application.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace Infrastructure.Identity
{
    public class AuthService(
        UserManager<ApplicationUser> userManager,
        IOptions<JwtSettings> jwtOptions,
        IEmailService emailService,
        IPhotoService photoService,
        ILogger<AuthService> logger) : IAuthService
    {
        private const string TokenProvider = "BookTheRoomWeb";
        private const string RefreshTokenName = "RefreshToken";
        private const string RefreshTokenExpiryName = "RefreshTokenExpiryTime";

        private readonly JwtSettings _jwt = jwtOptions.Value;

        public async Task<AuthResult<AuthResponse>> LoginAsync(string emailOrUsername, string password, CancellationToken token = default)
        {
            var user = await userManager.FindByEmailAsync(emailOrUsername) ??
                       await userManager.FindByNameAsync(emailOrUsername);

            // Same message for unknown user and wrong password: do not reveal which accounts exist.
            if (user is null || !await userManager.CheckPasswordAsync(user, password))
            {
                return AuthResult<AuthResponse>.Failure("Invalid login attempt.");
            }

            var tokens = await IssueTokens(user);

            return AuthResult<AuthResponse>.Success(new AuthResponse(tokens, ToDto(user)));
        }

        public async Task<AuthResult<AuthResponse>> RegisterAsync(RegisterUserModel model, CancellationToken token = default)
        {
            if (await userManager.FindByEmailAsync(model.Email) is not null)
            {
                return AuthResult<AuthResponse>.Failure("Email is already registered.");
            }

            if (await userManager.FindByNameAsync(model.Username) is not null)
            {
                return AuthResult<AuthResponse>.Failure("Username is already taken.");
            }

            var newUser = new ApplicationUser
            {
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                UserName = model.Username,
                PhoneNumber = model.PhoneNumber,
                BirthDate = model.BirthDate,
                Role = UserRole.User,
                Orders = new List<Order>(),
                Apartments = new List<Apartment>()
            };

            var createUserResult = await userManager.CreateAsync(newUser, model.Password);

            if (!createUserResult.Succeeded)
            {
                var errors = createUserResult.Errors.Select(e => e.Description).ToList();
                return AuthResult<AuthResponse>.Failure(string.Join(" ", errors), AuthErrorType.Validation, errors);
            }

            await userManager.AddToRoleAsync(newUser, UserRole.User);

            SendWelcomeEmail(newUser.Email);

            var tokens = await IssueTokens(newUser);

            return AuthResult<AuthResponse>.Success(new AuthResponse(tokens, ToDto(newUser)));
        }

        public async Task<AuthResult<AuthTokens>> RefreshTokenAsync(string? accessToken, string? refreshToken, CancellationToken token = default)
        {
            var principal = GetPrincipalFromExpiredToken(accessToken);

            var username = principal?.Identity?.Name;

            if (string.IsNullOrEmpty(username))
            {
                return AuthResult<AuthTokens>.Failure("Invalid access token or refresh token.");
            }

            var user = await userManager.FindByNameAsync(username);

            if (user is null)
            {
                return AuthResult<AuthTokens>.Failure("Invalid access token or refresh token.");
            }

            var storedRefreshToken = await userManager.GetAuthenticationTokenAsync(user, TokenProvider, RefreshTokenName);

            if (string.IsNullOrEmpty(storedRefreshToken) ||
                string.IsNullOrEmpty(refreshToken) ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(storedRefreshToken),
                    Encoding.UTF8.GetBytes(refreshToken)))
            {
                return AuthResult<AuthTokens>.Failure("Invalid refresh token.");
            }

            var expiryString = await userManager.GetAuthenticationTokenAsync(user, TokenProvider, RefreshTokenExpiryName);

            if (!TryParseExpiryTime(expiryString, out var expiryTime) || expiryTime < DateTime.UtcNow)
            {
                return AuthResult<AuthTokens>.Failure("Refresh token has expired.");
            }

            return AuthResult<AuthTokens>.Success(await IssueTokens(user));
        }

        public async Task LogoutAsync(string userId, CancellationToken token = default)
        {
            var user = await userManager.FindByIdAsync(userId);

            if (user is null) return;

            await userManager.RemoveAuthenticationTokenAsync(user, TokenProvider, RefreshTokenName);
            await userManager.RemoveAuthenticationTokenAsync(user, TokenProvider, RefreshTokenExpiryName);
        }

        public async Task<UserDTO?> GetUserByIdAsync(string userId, CancellationToken token = default)
        {
            var user = await userManager.FindByIdAsync(userId);

            return user is null ? null : ToDto(user);
        }

        public async Task<AuthResult<UserDTO>> UpdateProfileAsync(string userId, UpdateProfileModel model, CancellationToken token = default)
        {
            var user = await userManager.FindByIdAsync(userId);

            if (user is null)
            {
                return AuthResult<UserDTO>.Failure("User not found.", AuthErrorType.NotFound);
            }

            if (!string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase))
            {
                var owner = await userManager.FindByEmailAsync(model.Email);

                if (owner is not null && owner.Id != user.Id)
                {
                    return AuthResult<UserDTO>.Failure("Email is already registered.");
                }
            }

            var oldImage = user.Image;
            string? newImage = null;

            // Upload the new image first; the old one is deleted only after the user is saved,
            // so a failed update never leaves the profile without a picture.
            if (model.Image is not null)
            {
                var upload = await photoService.AddPhotoAsync(model.ImageFileName ?? "avatar", model.Image);
                newImage = upload.Url.ToString();
                user.Image = newImage;
            }

            user.Email = model.Email;
            user.PhoneNumber = model.PhoneNumber;
            user.FirstName = model.FirstName;
            user.LastName = model.LastName;

            IdentityResult updateResult;

            try
            {
                updateResult = await userManager.UpdateAsync(user);
            }
            catch
            {
                await DeleteUploadedImage(newImage);
                throw;
            }

            if (!updateResult.Succeeded)
            {
                await DeleteUploadedImage(newImage);

                var errors = updateResult.Errors.Select(e => e.Description).ToList();
                return AuthResult<UserDTO>.Failure("Could not update the user.", AuthErrorType.Validation, errors);
            }

            if (newImage is not null && !string.IsNullOrEmpty(oldImage) && oldImage != ApplicationUser.DefaultImage)
            {
                await photoService.DeletePhotosAsync([oldImage]);
            }

            return AuthResult<UserDTO>.Success(ToDto(user));
        }

        private async Task DeleteUploadedImage(string? imageUrl)
        {
            if (imageUrl is not null)
            {
                await photoService.DeletePhotosAsync([imageUrl]);
            }
        }

        private void SendWelcomeEmail(string? email)
        {
            if (string.IsNullOrEmpty(email)) return;

            // The account is already created: a mail server problem must not fail the registration.
            try
            {
                emailService.SendEmail(
                    email,
                    "Registration",
                    "Thanks for choosing Book The Room! Hope you will be satisfied with our service!");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send registration e-mail.");
            }
        }

        private async Task<AuthTokens> IssueTokens(ApplicationUser user)
        {
            var accessToken = GenerateJwtToken(user);
            var refreshToken = await GenerateAndStoreRefreshToken(user);

            return new AuthTokens(accessToken, refreshToken);
        }

        private string GenerateJwtToken(ApplicationUser user)
        {
            var authClaims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id),
                new(ClaimTypes.Name, user.UserName ?? "null"),
                new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                new(ClaimTypes.Role, user.Role),
                new(ClaimTypes.Email, user.Email ?? "null"),
                new(ClaimTypes.HomePhone, user.PhoneNumber ?? "null"),
                new(ClaimTypes.GivenName, user.FirstName ?? "null"),
                new(ClaimTypes.Surname, user.LastName ?? "null")
            };

            var jwtToken = new JwtSecurityToken
            (
                issuer: _jwt.Issuer,
                audience: _jwt.Audience,
                expires: DateTime.UtcNow.AddMinutes(_jwt.AccessTokenLifetimeMinutes),
                claims: authClaims,
                signingCredentials: new SigningCredentials(GetSigningKey(), SecurityAlgorithms.HmacSha256)
            );

            return new JwtSecurityTokenHandler().WriteToken(jwtToken);
        }

        private async Task<string> GenerateAndStoreRefreshToken(ApplicationUser user)
        {
            var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

            var result = await userManager.SetAuthenticationTokenAsync(user, TokenProvider, RefreshTokenName, refreshToken);

            if (!result.Succeeded)
            {
                throw new InvalidOperationException("Failed to save refresh token.");
            }

            await userManager.SetAuthenticationTokenAsync(user, TokenProvider, RefreshTokenExpiryName,
                DateTime.UtcNow.AddDays(_jwt.RefreshTokenLifetimeDays).ToString("O", CultureInfo.InvariantCulture));

            return refreshToken;
        }

        // Validates signature and algorithm but not lifetime: the access token is expected to be expired.
        private ClaimsPrincipal? GetPrincipalFromExpiredToken(string? token)
        {
            if (string.IsNullOrEmpty(token)) return null;

            var tokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = GetSigningKey(),
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = false,
                ClockSkew = TimeSpan.Zero
            };

            try
            {
                var principal = new JwtSecurityTokenHandler()
                    .ValidateToken(token, tokenValidationParameters, out SecurityToken securityToken);

                if (securityToken is not JwtSecurityToken jwtSecurityToken ||
                    !jwtSecurityToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
                {
                    return null;
                }

                return principal;
            }
            catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
            {
                // Invalid signature, malformed token etc. -> treated as a bad request, not a 500.
                return null;
            }
        }

        private SymmetricSecurityKey GetSigningKey() => new(Encoding.UTF8.GetBytes(_jwt.Key));

        // Expiry time is stored in ISO 8601 ("O") format. Older records were written with the
        // server's current culture, so fall back to it for backward compatibility.
        private static bool TryParseExpiryTime(string? value, out DateTime expiryTime)
        {
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out expiryTime))
                return true;

            return DateTime.TryParse(value, CultureInfo.CurrentCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out expiryTime);
        }

        private static UserDTO ToDto(ApplicationUser user) => new
        (
            user.Id,
            user.UserName,
            user.Email,
            user.PhoneNumber,
            user.FirstName,
            user.LastName,
            user.Image,
            user.Role,
            user.BirthDate,
            user.RegisteredAt
        );
    }
}
