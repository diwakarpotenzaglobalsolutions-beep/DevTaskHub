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
        return await (
            from recipient in _db.SupportTicketRecipients.AsNoTracking()
            join ticket in _db.SupportTickets.AsNoTracking() on recipient.SupportTicketId equals ticket.SupportTicketId
            join user in _db.Users.AsNoTracking() on ticket.RaisedByUserId equals user.UserID
            where recipient.UserId == currentUserId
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
        var ticket = await _db.SupportTickets
            .FirstOrDefaultAsync(t => t.SupportTicketId == ticketId, cancellationToken);

        if (ticket is null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Support ticket not found.");
        }

        if (ticket.Status == SupportTicketStatuses.Closed)
        {
            return false;
        }

        var isRecipient = await _db.SupportTicketRecipients.AsNoTracking()
            .AnyAsync(r => r.SupportTicketId == ticketId && r.UserId == currentUserId, cancellationToken);

        var currentUser = await _db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserID == currentUserId && !u.IsDeleted, cancellationToken);

        var isAdmin = currentUser?.RoleId == UserRole.Admin.ToId();

        if (!isRecipient && !isAdmin)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "Only assigned recipients or Admin can close this ticket.");
        }

        ticket.Status = SupportTicketStatuses.Closed;
        ticket.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<List<Guid>> ResolveRecipientIdsAsync(User raiser, CancellationToken cancellationToken)
    {
        var ids = new HashSet<Guid>();

        if (raiser.RoleId == UserRole.Developer.ToId())
        {
            if (raiser.ManagerId is Guid managerId)
            {
                var managerOk = await _db.Users.AsNoTracking()
                    .AnyAsync(u => u.UserID == managerId && u.IsActive && !u.IsDeleted, cancellationToken);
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