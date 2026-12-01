using DevTaskHubBackend.Data;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DevTaskHubBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = PlatformAccess.Policy)]
public sealed class PlatformController(ICompanyServices companies) : ControllerBase
{
    [HttpGet("Get-Companies")]
    public async Task<ActionResult<IReadOnlyList<PlatformCompanyDto>>> GetCompanies(
        [FromQuery] CompanySearchDto request, CancellationToken cancellationToken) =>
        Ok(await companies.GetCompaniesAsync(request, cancellationToken));

    [HttpPost("Create-Company")]
    [ProducesResponseType<PlatformCreatedCompanyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlatformCreatedCompanyDto>> CreateCompany(
        PlatformCreateCompanyDto request, CancellationToken cancellationToken)
    {
        var created = await companies.CreateForPlatformAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("Update-Company/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCompany(Guid id, UpdatePlatformCompanyDto request, CancellationToken cancellationToken)
    {
        await companies.UpdateForPlatformAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPut("Update-Company-Status/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(Guid id, UpdateCompanyStatusDto request, CancellationToken cancellationToken)
    {
        await companies.UpdateStatusAsync(id, request.IsActive!.Value, cancellationToken);
        return NoContent();
    }
}
