using Api.Contracts.Account;
using Api.Contracts.Token;
using Application.DTOs.Auth;
using Application.UseCases.Commands.Apartment;

namespace Api.Controllers
{
    // HTTP layer only: authentication logic lives in IAuthService.
    // Response shapes ({ token, refreshToken, user / newUser }) are kept for the frontend.
    [Route("api/[controller]")]
    [ApiController]
    public class AccountController(IAuthService authService, ISender sender) : ControllerBase
    {
        [HttpGet("{userId}")]
        [Authorize]
        [EnableRateLimiting("SlidingGet")]
        public async Task<IActionResult> GetUsersById(string userId, CancellationToken cancellationToken)
        {
            var user = await authService.GetUserByIdAsync(userId, cancellationToken);

            return user is null ? NotFound() : Ok(user);
        }

        [HttpPut("Edit")]
        [Authorize]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Edit([FromForm] EditProfileRequest request, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();

            if (userId is null) return Unauthorized();

            await using var imageStream = request.Image?.OpenReadStream();

            var result = await authService.UpdateProfileAsync(userId, new UpdateProfileModel(
                request.Email,
                request.PhoneNumber,
                request.FirstName,
                request.LastName,
                imageStream,
                request.Image?.FileName), cancellationToken);

            if (!result.IsSuccess) return ToErrorResponse(result);

            var user = result.Value!;

            // Apartments store a copy of the owner's contact data.
            var fullName = $"{user.FirstName} {user.LastName}".Trim();

            await sender.Send(new UpdateUserDataInUserApartmentsCommand(
                userId,
                new UpdateUserDataInUserApartmentsRequest(fullName, user.Email, user.PhoneNumber)), cancellationToken);

            return Ok(user);
        }

        [HttpPost("Login")]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Login([FromBody] AuthorizeRequest request, CancellationToken cancellationToken)
        {
            var result = await authService.LoginAsync(request.EmailOrUsername, request.Password, cancellationToken);

            if (!result.IsSuccess) return ToErrorResponse(result);

            var (tokens, user) = result.Value!;

            return Ok(new { token = tokens.Token, refreshToken = tokens.RefreshToken, user });
        }

        [HttpPost("Register")]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
        {
            var result = await authService.RegisterAsync(new RegisterUserModel(
                request.FirstName,
                request.LastName,
                request.Password,
                request.Email,
                request.Username,
                request.PhoneNumber,
                request.BirthDate), cancellationToken);

            if (!result.IsSuccess) return ToErrorResponse(result);

            var (tokens, newUser) = result.Value!;

            return Ok(new { token = tokens.Token, refreshToken = tokens.RefreshToken, newUser });
        }

        [HttpPost("Logout")]
        [Authorize]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> Logout(CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();

            if (userId is not null)
            {
                await authService.LogoutAsync(userId, cancellationToken);
            }

            return Ok(new { message = "Successfully logged out." });
        }

        [HttpPost("refresh-token")]
        [EnableRateLimiting("SlidingModify")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken)
        {
            var result = await authService.RefreshTokenAsync(request.Token, request.RefreshToken, cancellationToken);

            if (!result.IsSuccess) return ToErrorResponse(result);

            return Ok(new { token = result.Value!.Token, refreshToken = result.Value.RefreshToken });
        }

        private IActionResult ToErrorResponse<T>(AuthResult<T> result)
        {
            var body = new { message = result.Error, errors = result.Errors };

            return result.ErrorType switch
            {
                AuthErrorType.NotFound => NotFound(body),
                AuthErrorType.Unauthorized => Unauthorized(body),
                _ => BadRequest(body)
            };
        }
    }
}
