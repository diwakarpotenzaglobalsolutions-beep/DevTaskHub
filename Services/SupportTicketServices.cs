using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Services;

public interface ISupportTicketServices
{
    Task<SupportTicketListDto> CreateAsync(Guid currentUserId, CreateSupportTicketDto dto, CancellationToken cancellationToken = default);
    Task<List<SupportTicketListDto>> GetMyTicketsAsync(Guid currentUserId, CancellationToken cancellationToken = default);
    Task<List<SupportTicketListDto>> GetInboxAsync(Guid currentUserId, CancellationToken cancellationToken = default);
    Task<bool> CloseAsync(Guid currentUserId, Guid ticketId, CancellationToken cancellationToken = default);
    Task<List<SupportTicketCommentDto>> GetCommentsAsync(Guid currentUserId, Guid ticketId, int page, CancellationToken cancellationToken);
    Task<SupportTicketCommentDto> AddCommentAsync(Guid currentUserId, Guid ticketId,
        CreateSupportTicketCommentDto request, CancellationToken cancellationToken);
}

public class SupportTicketServices : ISupportTicketServices
{
    private readonly MySqlDbContext _db;

    public SupportTicketServices(MySqlDbContext db)
    {
        _db = db;
    }

    public async Task<SupportTicketListDto> CreateAsync(Guid currentUserId, CreateSupportTicketDto dto, CancellationToken cancellationToken)
    {
        var raiser = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserID == currentUserId && u.IsActive && !u.IsDeleted, cancellationToken);

        if (raiser is null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive.");
        }

        if (raiser.RoleId == UserRole.Admin.ToId())
        {
            throw new AppException(StatusCodes.Status403Forbidden, "Admin cannot raise support tickets.");
        }

        var issueType = dto.IssueType.Trim();
        if (!SupportTicketIssueTypes.All.Contains(issueType, StringComparer.Ordinal))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid issue type.");
        }

        var recipientIds = await ResolveRecipientIdsAsync(raiser, cancellationToken);
        if (recipientIds.Count == 0)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "No recipients found for this ticket.");
        }

        var now = DateTime.UtcNow;
        var ticket = new SupportTicket
        {
            SupportTicketId = Guid.CreateVersion7(),
            RaisedByUserId = currentUserId,
            IssueType = issueType,
            Description = dto.Description.Trim(),
            Status = SupportTicketStatuses.Open,
            CreatedAt = now,
            UpdatedAt = now
        };

        await _db.SupportTickets.AddAsync(ticket, cancellationToken);
        foreach (var userId in recipientIds)
        {
            await _db.SupportTicketRecipients.AddAsync(new SupportTicketRecipient
            {
                SupportTicketRecipientId = Guid.CreateVersion7(),
                SupportTicketId = ticket.SupportTicketId,
                UserId = userId
            }, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);

        return Map(ticket, raiser.FullName);
    }

    public async Task<List<SupportTicketListDto>> GetMyTicketsAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        return await (
            from ticket in _db.SupportTickets.AsNoTracking()
            join user in _db.Users.AsNoTracking() on ticket.RaisedByUserId equals user.UserID
            where ticket.RaisedByUserId == currentUserId
            orderby ticket.CreatedAt descending
            select new SupportTicketListDto
            {
                TicketId = ticket.SupportTicketId,
                IssueType = ticket.IssueType,
                Description = ticket.Description,
                Status = ticket.Status,
                RaisedByUserId = ticket.RaisedByUserId,
                RaisedByName = user.FullName,
                CreatedAt = ticket.CreatedAt
            }
        ).ToListAsync(cancellationToken);
    }

    public async Task<List<SupportTicketListDto>> GetInboxAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        var isAdmin = await _db.Users.AsNoTracking().AnyAsync(user => user.UserID == currentUserId &&
            user.IsActive && user.RoleId == UserRoles.AdminId, cancellationToken);
        return await (
            from ticket in _db.SupportTickets.AsNoTracking()
            join user in _db.Users.AsNoTracking() on ticket.RaisedByUserId equals user.UserID
            where isAdmin || _db.SupportTicketRecipients.Any(recipient =>
                recipient.SupportTicketId == ticket.SupportTicketId && recipient.UserId == currentUserId)
            orderby ticket.CreatedAt descending
            select new SupportTicketListDto
            {
                TicketId = ticket.SupportTicketId,
                IssueType = ticket.IssueType,
                Description = ticket.Description,
                Status = ticket.Status,
                RaisedByUserId = ticket.RaisedByUserId,
                RaisedByName = user.FullName,
                CreatedAt = ticket.CreatedAt
            }
        ).ToListAsync(cancellationToken);
    }

    public async Task<bool> CloseAsync(Guid currentUserId, Guid ticketId, CancellationToken cancellationToken)
    {
        var ticket = await RequireAccessAsync(currentUserId, ticketId, includeRequester: false, cancellationToken);

        if (ticket.Status == SupportTicketStatuses.Closed)
            return false;

        ticket.Status = SupportTicketStatuses.Closed;
        ticket.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<SupportTicketCommentDto>> GetCommentsAsync(Guid currentUserId, Guid ticketId, int page,
        CancellationToken cancellationToken)
    {
        await RequireAccessAsync(currentUserId, ticketId, includeRequester: true, cancellationToken);
        const int pageSize = 50;
        return await _db.SupportTicketComments.AsNoTracking().Where(comment => comment.SupportTicketId == ticketId)
            .OrderByDescending(comment => comment.CreatedAt).ThenByDescending(comment => comment.SupportTicketCommentId)
            .Skip((Math.Clamp(page, 1, int.MaxValue / pageSize) - 1) * pageSize).Take(pageSize)
            .Select(comment => new SupportTicketCommentDto(
                comment.SupportTicketCommentId, comment.AuthorUserId, comment.Text, comment.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<SupportTicketCommentDto> AddCommentAsync(Guid currentUserId, Guid ticketId,
        CreateSupportTicketCommentDto request, CancellationToken cancellationToken)
    {
        await RequireAccessAsync(currentUserId, ticketId, includeRequester: true, cancellationToken);
        var text = request.Text.Trim();
        if (text.Length is < 1 or > 2000)
            throw new AppException(StatusCodes.Status400BadRequest, "Enter a comment of up to 2,000 characters.");

        var comment = new SupportTicketComment
        {
            SupportTicketCommentId = Guid.CreateVersion7(),
            SupportTicketId = ticketId,
            AuthorUserId = currentUserId,
            Text = text,
            CreatedAt = DateTime.UtcNow
        };
        _db.SupportTicketComments.Add(comment);
        await _db.SaveChangesAsync(cancellationToken);
        return new SupportTicketCommentDto(comment.SupportTicketCommentId, comment.AuthorUserId, comment.Text, comment.CreatedAt);
    }

    private async Task<SupportTicket> RequireAccessAsync(Guid currentUserId, Guid ticketId, bool includeRequester,
        CancellationToken cancellationToken)
    {
        var role = await _db.Users.AsNoTracking().Where(user => user.UserID == currentUserId && user.IsActive)
            .Select(user => (Guid?)user.RoleId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive.");
        var tickets = includeRequester ? _db.SupportTickets.AsNoTracking() : _db.SupportTickets.AsQueryable();
        var ticket = await tickets.SingleOrDefaultAsync(ticket => ticket.SupportTicketId == ticketId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Support ticket not found.");

        if (role == UserRoles.AdminId || (includeRequester && ticket.RaisedByUserId == currentUserId) ||
            await _db.SupportTicketRecipients.AsNoTracking().AnyAsync(
                recipient => recipient.SupportTicketId == ticketId && recipient.UserId == currentUserId, cancellationToken))
            return ticket;

        throw new AppException(StatusCodes.Status403Forbidden, "You cannot access this support ticket.");
    }

    private async Task<List<Guid>> ResolveRecipientIdsAsync(User raiser, CancellationToken cancellationToken)
    {
        var ids = new HashSet<Guid>();

        if (raiser.RoleId == UserRole.Developer.ToId())
        {
            if (raiser.ManagerId is Guid managerId)
            {
                var managerOk = await _db.Users.AsNoTracking()
                    .AnyAsync(u => u.UserID == managerId && u.RoleId == UserRoles.ManagerId && u.IsActive, cancellationToken);
                if (managerOk)
                {
                    ids.Add(managerId);
                }
            }

            await AddRoleUsersAsync(UserRole.Hr, ids, cancellationToken);
            await AddRoleUsersAsync(UserRole.Admin, ids, cancellationToken);
        }
        else if (raiser.RoleId == UserRole.Manager.ToId())
        {
            await AddRoleUsersAsync(UserRole.Hr, ids, cancellationToken);
            await AddRoleUsersAsync(UserRole.Admin, ids, cancellationToken);
        }
        else if (raiser.RoleId == UserRole.Hr.ToId())
        {
            await AddRoleUsersAsync(UserRole.Admin, ids, cancellationToken);
        }

        ids.Remove(raiser.UserID);
        return ids.ToList();
    }

    private async Task AddRoleUsersAsync(UserRole role, HashSet<Guid> ids, CancellationToken cancellationToken)
    {
        var roleId = role.ToId();
        var users = await _db.Users.AsNoTracking()
            .Where(u => u.RoleId == roleId && u.IsActive && !u.IsDeleted)
            .Select(u => u.UserID)
            .ToListAsync(cancellationToken);

        foreach (var userId in users)
        {
            ids.Add(userId);
        }
    }

    private static SupportTicketListDto Map(SupportTicket ticket, string raisedByName) => new()
    {
        TicketId = ticket.SupportTicketId,
        IssueType = ticket.IssueType,
        Description = ticket.Description,
        Status = ticket.Status,
        RaisedByUserId = ticket.RaisedByUserId,
        RaisedByName = raisedByName,
        CreatedAt = ticket.CreatedAt
    };
}
