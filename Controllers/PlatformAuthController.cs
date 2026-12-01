using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DevTaskHubBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[RequestSizeLimit(8192)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformAuthController(IPlatformAuthServices platformAuth) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("PlatformSignIn")]
    [HttpPost("Login")]
    [ProducesResponseType<PlatformLoginResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PlatformLoginResponseDto>> Login(PlatformLoginDto request, CancellationToken cancellationToken)
    {
        var result = await platformAuth.LoginAsync(request, cancellationToken);
        if (result is null)
            return Accepted(new { requiresAuthenticator = true });
        return Ok(result);
    }
}
