using DevTaskHubBackend.Data;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DevTaskHubBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = PlatformAccess.Policy)]
public sealed class SystemAdminController(ISystemAdminServices systemAdmin, IPlatformAuthServices platformAuth) : ControllerBase
{
    [HttpPost("Add-System-Admin")]
    [ProducesResponseType<SystemAdminDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SystemAdminDto>> Add(AddSystemAdminDto request, CancellationToken cancellationToken)
    {
        var created = await systemAdmin.AddAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("Get-System-Admins")]
    public async Task<ActionResult<IReadOnlyList<SystemAdminDto>>> GetAdmins(CancellationToken cancellationToken) =>
        Ok(await systemAdmin.GetAdminsAsync(cancellationToken));

    [HttpGet("Get-My-Profile")]
    public async Task<ActionResult<SystemAdminProfileDto>> GetMyProfile(CancellationToken cancellationToken) =>
        Ok(await systemAdmin.GetMyProfileAsync(User.GetUserId(), cancellationToken));

    [HttpPut("Update-My-Profile")]
    public async Task<ActionResult<SystemAdminProfileDto>> UpdateMyProfile(UpdateSystemAdminProfileDto request, CancellationToken cancellationToken) =>
        Ok(await systemAdmin.UpdateMyProfileAsync(User.GetUserId(), request, cancellationToken));

    [HttpPost("Setup-Authenticator")]
    public async Task<ActionResult<AuthenticatorSetupDto>> SetupAuthenticator(CancellationToken cancellationToken) =>
        Ok(await platformAuth.SetupAuthenticatorAsync(User.GetUserId(), cancellationToken));

    [HttpPost("Enable-Authenticator")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> EnableAuthenticator(EnableAuthenticatorDto request, CancellationToken cancellationToken)
    {
        await platformAuth.EnableAuthenticatorAsync(User.GetUserId(), request.Code, cancellationToken);
        return NoContent();
    }

    [HttpGet("Get-Settings")]
    public async Task<ActionResult<SystemSettingsDto>> GetSettings(CancellationToken cancellationToken) =>
        Ok(await systemAdmin.GetSettingsAsync(cancellationToken));

    [HttpPut("Update-Settings")]
    public async Task<ActionResult<SystemSettingsDto>> UpdateSettings(UpdateSystemSettingsDto request, CancellationToken cancellationToken) =>
        Ok(await systemAdmin.UpdateSettingsAsync(User.GetUserId(), request, cancellationToken));

    [HttpGet("Get-Subscription-Plans")]
    public async Task<ActionResult<IReadOnlyList<SubscriptionPlanDto>>> GetPlans(CancellationToken cancellationToken) =>
        Ok(await systemAdmin.GetPlansAsync(cancellationToken));

    [HttpPost("Add-Subscription-Plan")]
    [ProducesResponseType<SubscriptionPlanDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SubscriptionPlanDto>> AddPlan(AddSubscriptionPlanDto request, CancellationToken cancellationToken)
    {
        var created = await systemAdmin.AddPlanAsync(User.GetUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("Update-Subscription-Plan/{id:guid}")]
    [ProducesResponseType<SubscriptionPlanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubscriptionPlanDto>> UpdatePlan(Guid id, UpdateSubscriptionPlanDto request, CancellationToken cancellationToken) =>
        Ok(await systemAdmin.UpdatePlanAsync(id, request, cancellationToken));

    [HttpGet("Get-Subscriptions")]
    public async Task<ActionResult<IReadOnlyList<SubscriptionDto>>> GetSubscriptions(
        [FromQuery] SubscriptionSearchDto request, CancellationToken cancellationToken) =>
        Ok(await systemAdmin.GetSubscriptionsAsync(request, cancellationToken));

    [HttpPost("Add-Subscription")]
    [ProducesResponseType<SubscriptionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubscriptionDto>> AddSubscription(AddSubscriptionDto request, CancellationToken cancellationToken)
    {
        var created = await systemAdmin.AddSubscriptionAsync(User.GetUserId(), request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("Get-Company-Admins")]
    public async Task<ActionResult<IReadOnlyList<CompanyAdminAuthenticatorDto>>> GetCompanyAdmins(
        [FromQuery] Guid companyId, CancellationToken cancellationToken) =>
        Ok(await systemAdmin.GetCompanyAdminsAsync(companyId, cancellationToken));

    [HttpPost("Reset-Company-Admin-Authenticator/{userId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetCompanyAdminAuthenticator(Guid userId, CancellationToken cancellationToken)
    {
        await systemAdmin.ResetCompanyAdminAuthenticatorAsync(userId, cancellationToken);
        return NoContent();
    }

    [HttpPut("Update-Subscription/{id:guid}")]
    [ProducesResponseType<SubscriptionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SubscriptionDto>> UpdateSubscription(Guid id, UpdateSubscriptionDto request, CancellationToken cancellationToken) =>
        Ok(await systemAdmin.UpdateSubscriptionAsync(id, request, cancellationToken));
}
