using DevTaskHubBackend.Data;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DevTaskHubBackend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RoleManageController : ControllerBase
    {
        
    private readonly IRoleManageServices _roleManageServices;

        public RoleManageController(IRoleManageServices roleManageServices)
        {
            _roleManageServices=roleManageServices;
        }
        [RoleAuthorize(UserRole.Admin,UserRole.Hr)]
        [HttpGet("Get-AllUser")]
        public async Task<IActionResult> GetAllUserAsync(CancellationToken cancellationToken)
        {
            var result=await _roleManageServices.GetAllUserAsync(cancellationToken);

            return Ok(new
            {
                success=true,
                message="Users retrieved successfully..",
                data=result
            });
        }
        [RoleAuthorize(UserRole.Admin,UserRole.Hr)]
        [HttpPost("Role-Assign")]
        public async Task<IActionResult> AssignRoleByUser(RoleAssignDto roleAssignDto, CancellationToken cancellationToken)
        {
            var result=await _roleManageServices.AssignRoleAsync(User.GetUserId(), roleAssignDto, cancellationToken);

            
            return Ok(new
            {
                success=true,
                message="Role assigned successfully."
            });
        }

        [RoleAuthorize(UserRole.Admin,UserRole.Hr)]
        [HttpGet("Get-AllRole")]
        public async Task<IActionResult> GetAllRoleList(CancellationToken cancellationToken)
        {
            var result = await _roleManageServices.GetAllRoleListAsync(cancellationToken);

            return Ok(new
            {
                success=true,
                message="All roles retrieved successfully.",
                data=result
            });
        }
    }
}
