using DevTaskHubBackend.Data;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DevTaskHubBackend.Controllers;

[Route("api/[controller]")]
[ApiController]
public class SupportTicketController : ControllerBase
{
    private readonly ISupportTicketServices _supportTicketServices;

    public SupportTicketController(ISupportTicketServices supportTicketServices)
    {
        _supportTicketServices = supportTicketServices;
    }

    [AllowAnonymous]
    [HttpGet("Issue-Types")]
    public IActionResult IssueTypes()
    {
        return Ok(new { success = true, data = SupportTicketIssueTypes.All });
    }

    [HttpPost("Create-Ticket")]
    [RoleAuthorize(UserRole.Developer, UserRole.Manager, UserRole.Hr)]
    public async Task<IActionResult> CreateTicket([FromBody] CreateSupportTicketDto dto, CancellationToken cancellationToken)
    {
        var result = await _supportTicketServices.CreateAsync(User.GetUserId(), dto, cancellationToken);
        return Ok(new { success = true, message = "Support ticket created.", data = result });
    }

    [HttpGet("My-Tickets")]
    [RoleAuthorize(UserRole.Developer, UserRole.Manager, UserRole.Hr)]
    public async Task<IActionResult> MyTickets(CancellationToken cancellationToken)
    {
        var result = await _supportTicketServices.GetMyTicketsAsync(User.GetUserId(), cancellationToken);
        return Ok(new { success = true, message = "Tickets fetched.", data = result });
    }

    [HttpGet("Inbox")]
    [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Admin)]
    public async Task<IActionResult> Inbox(CancellationToken cancellationToken)
    {
        var result = await _supportTicketServices.GetInboxAsync(User.GetUserId(), cancellationToken);
        return Ok(new { success = true, message = "Inbox fetched.", data = result });
    }

    [HttpPut("Close-Ticket/{ticketId:guid}")]
    [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Admin)]
    public async Task<IActionResult> CloseTicket(Guid ticketId, CancellationToken cancellationToken)
    {
        var updated = await _supportTicketServices.CloseAsync(User.GetUserId(), ticketId, cancellationToken);
        return Ok(new
        {
            success = true,
            message = updated ? "Ticket closed." : "Ticket was already closed.",
            data = new { updated }
        });
    }

    [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Developer)]
    [HttpGet("{ticketId:guid}/Comments")]
    public async Task<IActionResult> GetComments(Guid ticketId, CancellationToken cancellationToken, [FromQuery] int page = 1)
    {
        var comments = await _supportTicketServices.GetCommentsAsync(User.GetUserId(), ticketId, page, cancellationToken);
        return Ok(new { success = true, data = comments });
    }

    [RoleAuthorize(UserRole.Manager, UserRole.Hr, UserRole.Developer)]
    [HttpPost("{ticketId:guid}/Comments")]
    public async Task<IActionResult> AddComment(Guid ticketId, CreateSupportTicketCommentDto request, CancellationToken cancellationToken)
    {
        var comment = await _supportTicketServices.AddCommentAsync(User.GetUserId(), ticketId, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new { success = true, data = comment });
    }
}
