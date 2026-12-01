using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DevTaskHubBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[RequestSizeLimit(2 * 1024 * 1024)]
public sealed class CompanyController(ICompanyServices companies) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("Get-Plans")]
    public async Task<ActionResult<IReadOnlyList<SubscriptionPlanDto>>> GetPlans(CancellationToken cancellationToken) =>
        Ok(await companies.GetPublicPlansAsync(cancellationToken));

    [AllowAnonymous]
    [EnableRateLimiting("CompanyRegistration")]
    [HttpPost("Register")]
    [ProducesResponseType<CompanyRegistrationResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CompanyRegistrationResponseDto>> Register(
        CompanyRegistrationDto request, CancellationToken cancellationToken)
    {
        var registered = await companies.RegisterAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, registered);
    }

    [AllowAnonymous]
    [EnableRateLimiting("CompanyVerification")]
    [HttpPost("Verify-Email")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail(VerifyCompanyEmailDto request, CancellationToken cancellationToken)
    {
        await companies.VerifyEmailAsync(request, cancellationToken);
        return NoContent();
    }

    [AllowAnonymous]
    [EnableRateLimiting("CompanyVerification")]
    [HttpPost("Resend-Verification")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendVerification(ResendCompanyVerificationDto request, CancellationToken cancellationToken)
    {
        var developmentToken = await companies.ResendVerificationAsync(request, cancellationToken);
        return developmentToken is null
            ? Accepted()
            : Accepted(new { developmentVerificationToken = developmentToken });
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpGet("Get-My-Company")]
    public async Task<ActionResult<CompanyResponseDto>> GetMyCompany(CancellationToken cancellationToken) =>
        Ok(await companies.GetMyCompanyAsync(cancellationToken));

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpGet("Get-My-Subscription")]
    public async Task<ActionResult<CompanySubscriptionViewDto>> GetMySubscription(CancellationToken cancellationToken) =>
        Ok(await companies.GetMySubscriptionAsync(cancellationToken));

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpGet("Logo")]
    public async Task<IActionResult> Logo(CancellationToken cancellationToken)
    {
        var logo = await companies.GetLogoAsync(cancellationToken);
        return File(logo.Content, logo.ContentType);
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [RequestSizeLimit(2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2 * 1024 * 1024)]
    [HttpPut("Update-Logo")]
    public async Task<IActionResult> UpdateLogo(IFormFile? logo, CancellationToken cancellationToken) =>
        Ok(new { logoUrl = await companies.UpdateLogoAsync(User.GetUserId(), logo, cancellationToken) });

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpDelete("Remove-Logo")]
    public async Task<IActionResult> RemoveLogo(CancellationToken cancellationToken)
    {
        await companies.RemoveLogoAsync(User.GetUserId(), cancellationToken);
        return NoContent();
    }

    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [HttpPut("Update-My-Company")]
    public async Task<ActionResult<CompanyResponseDto>> UpdateMyCompany(
        UpdateMyCompanyDto request, CancellationToken cancellationToken) =>
        Ok(await companies.UpdateMyCompanyAsync(User.GetUserId(), request, cancellationToken));
}
