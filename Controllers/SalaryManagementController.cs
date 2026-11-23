using DevTaskHubBackend.Data;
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
        public async Task<IActionResult> CreateSalaryStructure(
    [FromBody] CreateSalaryStructureDto dto)
        {
            Guid currentUserId = User.GetUserId();
            bool result = await _salaryManagementServices.CreateSalaryStructureAsync(currentUserId,dto);
            return Ok(new
            {
                status = true,
                message = "Salary structure created successfully.",
            });
        }
    }
}
