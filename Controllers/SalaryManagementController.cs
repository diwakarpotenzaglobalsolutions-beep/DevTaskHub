using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DevTaskHubBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SalaryManagementController : ControllerBase
    {
        private readonly ISalaryManagementServices _salaryManagementServices;

        public SalaryManagementController(ISalaryManagementServices salaryManagementServices)
        {
            _salaryManagementServices = salaryManagementServices;
        }
        [HttpPost("Create-Salary-Structure")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> CreateSalaryStructure([FromBody] CreateSalaryStructureDto dto, CancellationToken cancellationToken)
        {
            Guid currentUserId = User.GetUserId();
            bool result = await _salaryManagementServices.CreateSalaryStructureAsync(currentUserId, dto, cancellationToken);
            return Ok(new
            {
                status = result,
                message = "Salary structure created successfully.",
            });
        }
        [HttpPut("Update-Salary-Structure/{salaryID:guid}")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> UpdateSalaryStructure(Guid salaryID, [FromBody] CreateSalaryStructureDto createSalaryStructureDto, CancellationToken cancellationToken)
        {
            Guid currentUserId = User.GetUserId();
            bool result = await _salaryManagementServices.UpdateSalaryStructureAsync(salaryID, createSalaryStructureDto, currentUserId, cancellationToken);
            return Ok(new
            {
                status = result,
                message = result ? "Salary structure updated successfully." : "No changes were made.",
            });
        }
        [HttpGet("Get-Employee-Salaries")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> GetEmployeeSalaries([FromQuery] Guid? userId, CancellationToken cancellationToken)
        {
            Guid currentUserId = User.GetUserId();
            var result = await _salaryManagementServices.GetEmployeeSalariesAsync(userId, currentUserId, cancellationToken);

            return Ok(new
            {
                status = true,
                message = "Employee salaries fetched successfully.",
                data = result
            });
        }
        [HttpPost("Calculate-Salary")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> CalculateSalary([FromBody] CalculateSalaryDto dto, CancellationToken cancellationToken)
        {
            var result = await _salaryManagementServices.CalculateSalaryAsync(dto, cancellationToken);

            return Ok(new
            {
                status = true,
                message = "Salary calculated successfully.",
                data = result
            });
        }
        [HttpPost("Generate-Salary-Slip")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> GenerateSalarySlip([FromBody] CalculateSalaryDto dto, CancellationToken cancellationToken)
        {
            var salarySlipId = await _salaryManagementServices.GenerateSalarySlipAsync(dto, cancellationToken);

            return Ok(new
            {
                status = true,
                message = "Salary slip generated successfully.",
                data = new
                {
                    salarySlipId,
                    status = SalarySlips.StatusBySalary
                }
            });
        }
        [HttpGet("Get-Employee-Salary-Slips")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> GetEmployeeSalarySlips([FromQuery] Guid userId, CancellationToken cancellationToken)
        {
            var data = await _salaryManagementServices.GetEmployeeSalarySlipsAsync(userId, User.GetUserId(), cancellationToken);
            return Ok(new { status = true, data });
        }

        [HttpGet("Get-Salary-Slip/{id:guid}")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr)]
        public async Task<IActionResult> GetSalarySlip(Guid id, CancellationToken cancellationToken)
        {
            var currentUserId = User.GetUserId();
            var result = await _salaryManagementServices.GetSalarySlipAsync(id, currentUserId, cancellationToken);
            return Ok(new
            {
                status = true,
                message = "Salary slip fetched successfully.",
                data = result
            });
        }

        [HttpGet("Get-My-Salary-Slips")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr, UserRole.Manager, UserRole.Developer)]
        public async Task<IActionResult> GetMySalarySlips(CancellationToken cancellationToken)
        {
            var currentUserId = User.GetUserId();

            var result = await _salaryManagementServices.GetMySalarySlipsAsync(currentUserId, cancellationToken);

            return Ok(new
            {
                status = true,
                message = "Salary slips fetched successfully.",
                data = result
            });
        }
        [HttpGet("Download-Salary-Slip/{id:guid}")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr, UserRole.Manager, UserRole.Developer)]
        public async Task<IActionResult> DownloadSalarySlip(Guid id, CancellationToken cancellationToken)
        {
            var currentUserId = User.GetUserId();

            var (pdfBytes, fileName) =
                await _salaryManagementServices.DownloadSalarySlipAsync(id, currentUserId, cancellationToken);

            Response.Headers.CacheControl = "no-store";
            Response.Headers.Pragma = "no-cache";
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return File(
                pdfBytes,
                "application/pdf",
                fileName);
        }
    }
}
