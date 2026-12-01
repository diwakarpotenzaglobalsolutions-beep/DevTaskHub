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
    public class LeaveApplicationContrller : ControllerBase
    {

        private readonly ILeaveApplicationServices _leaveApplicationServices;


        public LeaveApplicationContrller(ILeaveApplicationServices leaveApplicationServices)
        {
            _leaveApplicationServices = leaveApplicationServices;
        }

        [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Developer)]
        [HttpGet("Get-Available-Leave-Types")]
        public async Task<IActionResult> GetAvailableLeaveTypes(CancellationToken cancellationToken)
        {
            var result = await _leaveApplicationServices.GetAvailableLeaveTypesAsync(User.GetUserId(), cancellationToken);
            return Ok(new { statusCode = StatusCodes.Status200OK, data = result });
        }

        [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Developer)]
        [HttpPost("Apply-Leave")]
        public async Task<IActionResult> ApplyLeave([FromBody] ApplyLeaveDto dto)
        {
            Guid currentUserId = User.GetUserId();
            bool result = await _leaveApplicationServices.ApplyLeaveAsync(currentUserId, dto);
            return Ok(new
            {
                statusCode = StatusCodes.Status200OK,
                message = "Leave applied successfully.",
                data = result
            });
        }

        [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Developer)]
        [HttpGet("Get-My-Leaves")]
        public async Task<IActionResult> GetMyLeaves()
        {
            Guid currentUserId = User.GetUserId();

            var result = await _leaveApplicationServices.GetMyLeavesAsync(currentUserId);

            return Ok(new
            {
                statusCode = StatusCodes.Status200OK,
                message = "My leaves fetched successfully.",
                data = result
            });
        }
        [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Developer)]
        [HttpPut("Cancel-Leave/{id:guid}")]
        public async Task<IActionResult> CancelLeave(Guid id)
        {
            Guid currentUserId = User.GetUserId();
            bool result = await _leaveApplicationServices.CancelLeaveAsync(currentUserId, id);

            return Ok(new
            {
                status = result,
                message = "Leave cancelled successfully.",
            });
        }

        [HttpGet("Get-Pending-Leaves")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr, UserRole.Manager)]
        public async Task<IActionResult> GetPendingLeaves()
        {
            Guid currentUserId = User.GetUserId();
            var result = await _leaveApplicationServices.GetPendingLeavesAsync(currentUserId);
            return Ok(new
            {
                status = true,
                message = "Pending leaves fetched successfully.",
                data = result
            });
        }

        [HttpPut("Approve-And-Reject-Leave/{leaveRequestId:guid}")]
        [RoleAuthorize(UserRole.Admin, UserRole.Hr, UserRole.Manager)]
        public async Task<IActionResult> ApproveLeave(Guid leaveRequestId, ReViewLeaveDto dto)
        {
            Guid currentUserId = User.GetUserId();
            bool result = await _leaveApplicationServices.ReviewLeaveAsync(currentUserId, leaveRequestId, dto, HttpContext.RequestAborted);
            return Ok(new
            {
                status = result,
                message = "Leave approved successfully.",
            });
        }

        [HttpGet("Get-Leaves-History")]
        [RoleAuthorize(UserRole.Admin, UserRole.Developer, UserRole.Hr, UserRole.Manager)]
        public async Task<IActionResult> GetLeavesHistory()
        {
            Guid currentUserId = User.GetUserId();
            var result = await _leaveApplicationServices.GetLeavesHistoryAsync(currentUserId, HttpContext.RequestAborted);
            return Ok(new
            {
                statusCode = StatusCodes.Status200OK,
                message = "Leave history fetched successfully.",
                data = result
            });
        }

        /// <summary>
        /// Month-wise calendar: which employee is on leave on which date (default status: Approved).
        /// </summary>
        [HttpGet("Get-Leave-Calendar")]
        [RoleAuthorize(UserRole.Admin, UserRole.Developer, UserRole.Hr, UserRole.Manager)]
        public async Task<IActionResult> GetLeaveCalendar(
            [FromQuery] int? year,
            [FromQuery] int? month,
            [FromQuery] Guid? userId,
            [FromQuery] LeaveStatus? status,
            CancellationToken cancellationToken)
        {
            var result = await _leaveApplicationServices.GetLeaveCalendarAsync(
                User.GetUserId(),
                year,
                month,
                userId,
                status,
                cancellationToken);

            return Ok(new
            {
                statusCode = StatusCodes.Status200OK,
                message = "Leave calendar fetched successfully.",
                data = result
            });
        }

    }
}
