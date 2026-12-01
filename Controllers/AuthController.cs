using DevTaskHubBackend.Data;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DevTaskHubBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {

        private readonly IAuthServices _authServices;

        public AuthController(IAuthServices authServices)
        {
            _authServices = authServices;
        }

        [RoleAuthorize(UserRole.Hr)]
        [HttpPost("Register")]

        public async Task<IActionResult> RegisterAsync([FromBody] RegisterRequestDto registerResponseDto, CancellationToken cancellationToken)
        {
            var result = await _authServices.RegisterUserAsync(User.GetUserId(), registerResponseDto, cancellationToken);

            return Ok(new
            {
                success = true,
                message = "User register successfully.",
                data = result
            });
        }

        [AllowAnonymous]
        [EnableRateLimiting("CompanySignIn")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [HttpPost("Login")]
        [ProducesResponseType(StatusCodes.Status202Accepted)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> LoginAsync([FromBody] LoginDto loginDto, CancellationToken cancellationToken)
        {
            var result = await _authServices.LoginAsync(loginDto, cancellationToken);
            if (result.ChallengeToken is { } challengeToken)
                return Accepted(new { requiresAuthenticator = true, challengeToken, expiresInSeconds = 180 });

            return Ok(new
            {
                success = true,
                message = "Login Successfull.",
                data = result
            });
        }

        [AllowAnonymous]
        [EnableRateLimiting("CompanySignIn")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [HttpPost("Verify-Authenticator")]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> VerifyLoginAuthenticator(VerifyLoginAuthenticatorDto request,
            CancellationToken cancellationToken)
        {
            var result = await _authServices.VerifyLoginAuthenticatorAsync(request, cancellationToken);
            return Ok(new { success = true, message = "Login successful.", data = result });
        }

        [Authorize]
        [HttpPost("Setup-Authenticator")]
        public async Task<IActionResult> SetupAuthenticator(CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();
            var result = await _authServices.SetupAuthenticatorAsync(userId, cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Scan the QR code in Google Authenticator (or enter the shared key), then call Enable-Authenticator with a 6-digit code.",
                data = result
            });
        }

        [Authorize]
        [HttpPost("Enable-Authenticator")]
        public async Task<IActionResult> EnableAuthenticator([FromBody] EnableAuthenticatorDto request, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();
            await _authServices.EnableAuthenticatorAsync(userId, request, cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Authenticator enabled. Login will require a 6-digit code."
            });
        }

        [RoleAuthorize(UserRole.Admin)]
        [HttpPost("Reset-Authenticator-For-User/{userId:guid}")]
        public async Task<IActionResult> ResetAuthenticatorForUser(Guid userId, CancellationToken cancellationToken)
        {
            await _authServices.ResetAuthenticatorForUserAsync(userId, cancellationToken);

            return Ok(new
            {
                success = true,
                message = "Authenticator reset. User can set it up again with Setup-Authenticator and Enable-Authenticator."
            });
        }

        [AllowAnonymous]
        [EnableRateLimiting("CompanySignIn")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [HttpPost("Refresh-Token")]

        public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenDto refreshTokenDto,
            CancellationToken cancellationToken)
        {
            var result = await _authServices.RefreshTokenAsync(refreshTokenDto, cancellationToken)
                ?? throw new AppException(StatusCodes.Status401Unauthorized, "Invalid or expired refresh token.");

            return Ok(new
            {
                success = true,
                message = "Get refresh token successfully.",
                data = result
            });
        }

        [Authorize]
        [HttpPost("Chnage-Password")]
        public async Task<IActionResult> ChnagePassword([FromBody] ChnagePasswordDto chnagePasswordDto)
        {
            var userId = User.GetUserId();

            var result = await _authServices.ChnagePassword(userId, chnagePasswordDto);

            Console.WriteLine(result);

            return Ok(new
            {
                status = true,
                message = "Chnage password successfull."
            });
        }

        [Authorize]
        [HttpGet("Get-Profile-Details")]
        public async Task<IActionResult> GetProfileDetails()
        {
            var userId = User.GetUserId();
            var result = await _authServices.GetProfileDetails(userId);
            return Ok(new
            {

                status = true,
                message = "Get profile details successfull.",
                data = result
            });
        }

        [RoleAuthorize(UserRole.Admin)]
        [HttpPost("ActiveAndDeActiveUser-User")]

        public async Task<IActionResult> ActiveAndDeActiveUser(ActiveAndDeActiveUserDto activeAndDeActiveUserDto)
        {

            Guid currentId = User.GetUserId();

            if (currentId == Guid.Empty)
            {
                return Unauthorized();
            }
            var result = await _authServices.ActiveAndDeActiveUserAsync(activeAndDeActiveUserDto);

            return Ok(new
            {
                Success = result,
                Message = activeAndDeActiveUserDto.Active == 0 ? "User deactivated successfully." : "User actived successfully."
            });
        }

        [Authorize]
        [HttpPost("Edit-Profile")]
        public async Task<IActionResult> EditProfile([FromBody] EditProfileDto request)
        {
            Guid userId = User.GetUserId();

            if (userId == Guid.Empty)
            {
                return Unauthorized(new
                {
                    Success = false,
                    Message = "Unauthorized access."
                });
            }
            var result = await _authServices.EditProfileAsync(userId, request);

            return Ok(new
            {
                Success = true,
                Message = "Profile updated successfully.",
                Data = result
            });

        }

        [HttpPost("Assign-Developer")]
        [RoleAuthorize(UserRole.Admin)]
        public async Task<IActionResult> AssignDeveloper([FromBody] AssignDevloperDto request, CancellationToken cancellationToken)
        {
            await _authServices.AssignDevloperToManagerAsync(request, cancellationToken);

            return Ok(new
            {
                Success = true,
                Message = "Developer assigned to Project Manager successfully."
            });
        }

        [HttpGet("My-developers")]
        [RoleAuthorize(UserRole.Admin, UserRole.Manager)]
        public async Task<IActionResult> GetMyDevelopers(
        CancellationToken cancellationToken)
        {
            Guid managerId = User.GetUserId();

            if (managerId == Guid.Empty)
                return Unauthorized();

            var developers = await _authServices.GetMyDevelopersAsync(
                managerId,
                cancellationToken);

            return Ok(new
            {
                Success = true,
                Message = "Developers retrieved successfully.",
                Data = developers
            });
        }

        [HttpGet("Manager-Developers")]
        [RoleAuthorize(UserRole.Admin)]
        public async Task<IActionResult> GetManagerDevelopers(CancellationToken cancellationToken)
        {
            var result = await _authServices.GetManagerDevelopersAsync(
                cancellationToken);

            return Ok(new
            {
                Success = true,
                Message = "Manager and developer details retrieved successfully.",
                Data = result
            });
        }

        [HttpPut("Update-Profile-Image")]
        [Authorize]
        [RequestSizeLimit(3 * 1024 * 1024)]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UpdateProfileImage([FromForm] UpdateProfileImageDto dto, CancellationToken cancellationToken)
        {
            var userId = User.GetUserId();
            var imageUrl = await _authServices.UpdateProfileImageAsync(userId, dto.Image, cancellationToken);
            return Ok(new
            {
                status = true,
                message = "Profile image updated successfully.",
                data = new
                {
                    profileImage = imageUrl
                }
            });
        }

        [Authorize]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [HttpGet("/profile-images/{fileName}")]
        [HttpGet("/profile-images/{companyId:guid}/{fileName}")]
        [HttpGet("Profile-Image/{fileName}")]
        [HttpGet("Profile-Image/{companyId:guid}/{fileName}")]
        public async Task<IActionResult> GetProfileImage([FromRoute] Guid? companyId, string fileName, CancellationToken cancellationToken)
        {
            var (stream, contentType) = await _authServices.GetProfileImageAsync(
                User.GetUserId(), companyId, fileName, cancellationToken);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(stream, contentType);
        }
    }


}
