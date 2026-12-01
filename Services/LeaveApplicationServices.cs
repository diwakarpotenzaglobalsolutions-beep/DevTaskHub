using System;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Services;

public interface ILeaveApplicationServices
{
    Task<List<AvailableLeaveTypeDto>> GetAvailableLeaveTypesAsync(Guid currentUserId, CancellationToken cancellationToken = default);
    Task<bool> ApplyLeaveAsync(Guid currentUserID, ApplyLeaveDto applyLeaveDto, CancellationToken cancellationToken = default);
    Task<List<MyLeaveDto>> GetMyLeavesAsync(Guid currentUserId, CancellationToken cancellationToken = default);
    Task<bool> CancelLeaveAsync(Guid currentUserID, Guid leaveRequestID, CancellationToken cancellationToken = default);
    Task<List<PendingLeaveDto>> GetPendingLeavesAsync(Guid currentUserId, CancellationToken cancellationToken = default);

    Task<bool> ReviewLeaveAsync(Guid currentUserId, Guid leaveRequestId, ReViewLeaveDto dto, CancellationToken cancellationToken = default);

     Task<List<LeaveHistoryDto>> GetLeavesHistoryAsync(Guid currentUserId,CancellationToken cancellationToken=default);

    Task<LeaveCalendarResponseDto> GetLeaveCalendarAsync(
        Guid currentUserId,
        int? year,
        int? month,
        Guid? employeeUserId,
        LeaveStatus? status,
        CancellationToken cancellationToken = default);
}

public class LeaveApplicationServices : ILeaveApplicationServices
{
    private readonly MySqlDbContext _mySqlDbContext;

    public LeaveApplicationServices(MySqlDbContext mySqlDbContext)
    {
        _mySqlDbContext = mySqlDbContext;
    }


    public async Task<List<AvailableLeaveTypeDto>> GetAvailableLeaveTypesAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        var activeUser = await _mySqlDbContext.Users.AsNoTracking()
            .AnyAsync(user => user.UserID == currentUserId && user.IsActive && !user.IsDeleted, cancellationToken);
        if (!activeUser)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        return await _mySqlDbContext.LeaveTypes.AsNoTracking()
            .Where(leaveType => leaveType.IsActive)
            .OrderBy(leaveType => leaveType.Name)
            .Select(leaveType => new AvailableLeaveTypeDto(leaveType.LeaveTypeId, leaveType.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ApplyLeaveAsync(Guid currentUserID, ApplyLeaveDto applyLeaveDto, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        if (applyLeaveDto.EndDate < applyLeaveDto.StartDate)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "End date cannot be before start date.");
        }
        var indiaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        var indiaTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, indiaTimeZone);

        var today = DateOnly.FromDateTime(indiaTime);

        if (applyLeaveDto.StartDate < today)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Past date leave is not allowed.");
        }
        if (applyLeaveDto.StartDate.Year != applyLeaveDto.EndDate.Year)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Cross-year leave is not supported yet.");
        }
        var leaveType = await _mySqlDbContext.LeaveTypes.AsTracking().FirstOrDefaultAsync(x => x.LeaveTypeId == applyLeaveDto.LeaveTypeId && x.IsActive, cancellationToken);
        if (leaveType == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Active leave type not found.");
        }
        decimal totalDays = applyLeaveDto.EndDate.DayNumber - applyLeaveDto.StartDate.DayNumber + 1;
        var overlappingLeave = await _mySqlDbContext.LeaveRequests.AsNoTracking().AnyAsync(x => x.UserId == currentUserID && (x.Status == LeaveStatus.Pending.ToString() || x.Status == LeaveStatus.Approved.ToString()) && x.StartDate <= applyLeaveDto.EndDate && x.EndDate >= applyLeaveDto.StartDate);
        if (overlappingLeave)
        {
            throw new AppException(StatusCodes.Status409Conflict, "You already have a leave request for these dates.");
        }
        if (leaveType.IsPaid)
        {
            var balance = await _mySqlDbContext.EmployeeLeaveBalances.AsNoTracking().FirstOrDefaultAsync(
                    x => x.UserId == currentUserID && x.LeaveTypeId == applyLeaveDto.LeaveTypeId && x.Year == applyLeaveDto.StartDate.Year, cancellationToken);

            if (balance == null)
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Leave balance has not been allocated.");
            }


            var pendingDays = await _mySqlDbContext.LeaveRequests.AsNoTracking().Where(x => x.UserId == currentUserID && x.LeaveTypeId == applyLeaveDto.LeaveTypeId && x.Status == LeaveStatus.Pending.ToString() && x.StartDate.Year == applyLeaveDto.StartDate.Year).SumAsync(x => (decimal?)x.TotalDays, cancellationToken) ?? 0m;

            decimal availableDays = balance.AllocatedDays - balance.UsedDays - pendingDays;

            if (totalDays > availableDays)
            {
                throw new AppException(StatusCodes.Status400BadRequest, $"Insufficient leave balance. Available: {availableDays} days.");
            }
        }

        var leaveRequest = new LeaveRequests
        {
            LeaveRequestId = Guid.CreateVersion7(),
            UserId = currentUserID,
            LeaveTypeId = applyLeaveDto.LeaveTypeId,
            StartDate = applyLeaveDto.StartDate,
            EndDate = applyLeaveDto.EndDate,
            TotalDays = totalDays,
            Reason = applyLeaveDto.Reason.Trim(),
            Status = LeaveStatus.Pending.ToString(),
            CreatedAt = DateTime.UtcNow
        };

        _mySqlDbContext.LeaveRequests.Add(leaveRequest);

        await _mySqlDbContext.SaveChangesAsync(cancellationToken);

        return true;
    }


    public async Task<List<MyLeaveDto>> GetMyLeavesAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserId && u.IsActive && !u.IsDeleted, cancellationToken);

        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        var leaveList = await (
            from leave in _mySqlDbContext.LeaveRequests.AsNoTracking()

            join leaveType in _mySqlDbContext.LeaveTypes.AsNoTracking()
                on leave.LeaveTypeId equals leaveType.LeaveTypeId

            where leave.UserId == currentUserId

            orderby leave.CreatedAt descending

            select new MyLeaveDto
            {
                LeaveRequestId = leave.LeaveRequestId,
                LeaveTypeId = leave.LeaveTypeId,
                LeaveTypeName = leaveType.Name,
                StartDate = leave.StartDate,
                EndDate = leave.EndDate,
                TotalDays = leave.TotalDays,
                Reason = leave.Reason,
                Status = leave.Status,
                RejectionReason = leave.RejectionReason,
                ReviewedAt = leave.ReviewedAt,
                CreatedAt = leave.CreatedAt
            }
        ).ToListAsync(cancellationToken);

        return leaveList;
    }


    public async Task<bool> CancelLeaveAsync(Guid currentUserID, Guid leaveRequestID, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }
        var leaveRequset = await _mySqlDbContext.LeaveRequests.FirstOrDefaultAsync(x => x.LeaveRequestId == leaveRequestID, cancellationToken);
        if (leaveRequset == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Leave request not found.");
        }
        if (leaveRequset.UserId != currentUserID)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You can cancel only your own leave request.");
        }
        if (leaveRequset.Status != LeaveStatus.Pending.ToString())
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Only pending leave requests can be cancelled.");
        }
        leaveRequset.Status = LeaveStatus.Cancelled.ToString();
        leaveRequset.UpdatedAt = DateTime.UtcNow;
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);

        return true;
    }


    public async Task<List<PendingLeaveDto>> GetPendingLeavesAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        bool isHR = currentUser.RoleId == UserRole.Hr.ToId();
        bool isManager = currentUser.RoleId == UserRole.Manager.ToId();


        var query = _mySqlDbContext.LeaveRequests
            .AsNoTracking()
            .Join(_mySqlDbContext.Users.AsNoTracking(), leave => leave.UserId, employee => employee.UserID, (leave, employee) => new { leave, employee }
            ).Join(_mySqlDbContext.LeaveTypes.AsNoTracking(), x => x.leave.LeaveTypeId, leaveType => leaveType.LeaveTypeId, (x, leaveType) => new
            {
                x.leave,
                x.employee,
                leaveType
            }).Where(x => x.leave.Status == LeaveStatus.Pending.ToString() && x.employee.IsActive && !x.employee.IsDeleted);


        if (isHR)
        {
            query = query.Where(x => x.employee.RoleId == UserRole.Developer.ToId() || x.employee.RoleId == UserRole.Manager.ToId());
        }
        else if (isManager)
        {

            query = query.Where(x => x.employee.RoleId == UserRole.Developer.ToId() && x.employee.ManagerId == currentUserId);
        }

        return await query
            .OrderBy(x => x.leave.CreatedAt)
            .Select(x => new PendingLeaveDto
            {
                LeaveRequestId = x.leave.LeaveRequestId,
                UserId = x.employee.UserID,
                EmployeeName = x.employee.FullName,
                EmployeeEmail = x.employee.Email,
                LeaveTypeId = x.leave.LeaveTypeId,
                LeaveTypeName = x.leaveType.Name,
                StartDate = x.leave.StartDate,
                EndDate = x.leave.EndDate,
                TotalDays = x.leave.TotalDays,
                Reason = x.leave.Reason,
                Status = x.leave.Status,
                CreatedAt = x.leave.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ReviewLeaveAsync(Guid currentUserId, Guid leaveRequestId, ReViewLeaveDto dto, CancellationToken cancellationToken)
    {
        var strategy = _mySqlDbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            token => ReviewLeaveCoreAsync(currentUserId, leaveRequestId, dto, token),
            cancellationToken);
    }

    private async Task<bool> ReviewLeaveCoreAsync(Guid currentUserId, Guid leaveRequestId, ReViewLeaveDto dto, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserId && u.IsActive && !u.IsDeleted, cancellationToken);

        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        bool isHR = currentUser.RoleId == UserRole.Hr.ToId();
        bool isManager = currentUser.RoleId == UserRole.Manager.ToId();

        if (dto.Status != LeaveStatus.Approved && dto.Status != LeaveStatus.Rejected)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Status must be Approved or Rejected.");
        }

        await using var transaction = await _mySqlDbContext.Database.BeginTransactionAsync(cancellationToken);

        var leaveDetails = await _mySqlDbContext.LeaveRequests.AsNoTracking().Join(_mySqlDbContext.Users.AsNoTracking(), leave => leave.UserId, employee => employee.UserID,
                (leave, employee) => new
                {
                    leave,
                    employee
                }).Join(_mySqlDbContext.LeaveTypes.AsNoTracking(), x => x.leave.LeaveTypeId, leaveType => leaveType.LeaveTypeId,
                (x, leaveType) => new
                {
                    x.leave,
                    x.employee,
                    leaveType
                }).Where(x => x.leave.LeaveRequestId == leaveRequestId).FirstOrDefaultAsync(cancellationToken);

        if (leaveDetails == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Leave request not found.");
        }

        var leaveRequest = leaveDetails.leave;
        var employee = leaveDetails.employee;
        var leaveType = leaveDetails.leaveType;

        if (!employee.IsActive || employee.IsDeleted)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "Employee account is inactive or deleted.");
        }

        if (leaveRequest.UserId == currentUserId)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You cannot review your own leave.");
        }

        bool canReview = false;

        if (isAdmin)
        {
            canReview = true;
        }
        else if (isHR)
        {
            canReview = employee.RoleId == UserRole.Developer.ToId() || employee.RoleId == UserRole.Manager.ToId();
        }
        else if (isManager)
        {

            canReview = employee.RoleId == UserRole.Developer.ToId() && employee.ManagerId == currentUserId;
        }
        if (!canReview)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You are not authorized to review this employee's leave.");
        }
        if (leaveRequest.Status != LeaveStatus.Pending.ToString())
        {
            throw new AppException(StatusCodes.Status409Conflict, "Only pending leave requests can be reviewed.");
        }
        DateTime now = DateTime.UtcNow;

        if (dto.Status == LeaveStatus.Approved)
        {
            int leaveYear = leaveRequest.StartDate.Year;

            if (leaveRequest.EndDate.Year != leaveYear)
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Cross-year leave approval is not supported.");
            }
            if (leaveType.IsPaid)
            {
                var balanceExists = await _mySqlDbContext.EmployeeLeaveBalances.AsNoTracking().AnyAsync(x => x.UserId == employee.UserID && x.LeaveTypeId == leaveRequest.LeaveTypeId && x.Year == leaveYear, cancellationToken);

                if (!balanceExists)
                {
                    throw new AppException(StatusCodes.Status400BadRequest, "Employee leave balance not found.");
                }
            }
        }

        string newStatus = dto.Status.ToString();

        int updatedRequests = await _mySqlDbContext.LeaveRequests.Where(x =>
                x.LeaveRequestId == leaveRequestId &&
                x.CompanyId == currentUser.CompanyId &&
                x.UserId == employee.UserID &&
                (!isManager || _mySqlDbContext.Users.Any(user => user.UserID == x.UserId && user.IsActive &&
                    user.RoleId == UserRoles.DeveloperId && user.ManagerId == currentUserId)) &&
                x.Status == LeaveStatus.Pending.ToString()).ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.Status, newStatus).SetProperty(x => x.ReviewedByUserId, (Guid?)currentUserId)
                    .SetProperty(x => x.ReviewedAt, (DateTime?)now)
                    .SetProperty(x => x.RejectionReason, dto.Status == LeaveStatus.Rejected
                            ? dto.RejectionReason?.Trim()
                            : null)
                    .SetProperty(x => x.UpdatedAt, (DateTime?)now), cancellationToken);

        if (updatedRequests == 0)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Leave status has changed. Please refresh and try again.");
        }

        if (dto.Status == LeaveStatus.Approved && leaveType.IsPaid)
        {
            int updatedBalances =
                await _mySqlDbContext.EmployeeLeaveBalances
                    .Where(x => x.CompanyId == currentUser.CompanyId && x.UserId == employee.UserID &&
                        x.LeaveTypeId == leaveRequest.LeaveTypeId && x.Year == leaveRequest.StartDate.Year &&
                        x.UsedDays + leaveRequest.TotalDays <= x.AllocatedDays)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.UsedDays, x => x.UsedDays + leaveRequest.TotalDays)
                            .SetProperty(x => x.UpdatedAt, (DateTime?)now), cancellationToken);
            if (updatedBalances == 0)
            {
                throw new AppException(StatusCodes.Status409Conflict, "Insufficient leave balance or balance changed.");
            }
        }
        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    public async Task<List<LeaveHistoryDto>> GetLeavesHistoryAsync(Guid currentUserId,CancellationToken cancellationToken)
    {
       
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(
                u => u.UserID == currentUserId &&u.IsActive &&!u.IsDeleted,cancellationToken);

        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden,"User not found or account is inactive/deleted.");
        }
        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        bool isHR = currentUser.RoleId == UserRole.Hr.ToId();
        bool isManager = currentUser.RoleId == UserRole.Manager.ToId();
        bool isDeveloper = currentUser.RoleId == UserRole.Developer.ToId();

        var query = _mySqlDbContext.LeaveRequests
            .AsNoTracking()
            .Join(
                _mySqlDbContext.Users.AsNoTracking(),
                leave => leave.UserId,
                employee => employee.UserID,
                (leave, employee) => new
                {
                    leave,
                    employee
                })
            .Join(_mySqlDbContext.LeaveTypes.AsNoTracking(),
                x => x.leave.LeaveTypeId,
                leaveType => leaveType.LeaveTypeId,
                (x, leaveType) => new
                {
                    x.leave,
                    x.employee,
                    leaveType
                })
            .Where(x =>x.leave.Status == LeaveStatus.Approved.ToString() ||x.leave.Status == LeaveStatus.Rejected.ToString() ||x.leave.Status == LeaveStatus.Cancelled.ToString());

        if (isHR)
        {
            query = query.Where(x => x.employee.UserID == currentUserId || x.employee.RoleId == UserRole.Manager.ToId() || x.employee.RoleId == UserRole.Developer.ToId());
        }
        else if (isManager)
        {

            query = query.Where(x => x.employee.UserID == currentUserId ||
                (
                    x.employee.RoleId == UserRole.Developer.ToId() &&
                    x.employee.ManagerId == currentUserId
                ));
        }
        else if (isDeveloper)
        {

            query = query.Where(x => x.employee.UserID == currentUserId);
        }
        else if (!isAdmin)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "You cannot access leave history.");
        }

        return await query.OrderByDescending(x => x.leave.ReviewedAt ?? x.leave.UpdatedAt)
            .Select(x => new LeaveHistoryDto
            {
                LeaveRequestId = x.leave.LeaveRequestId,
                UserId = x.employee.UserID,
                EmployeeName = x.employee.FullName,
                EmployeeEmail = x.employee.Email,
                LeaveTypeId = x.leave.LeaveTypeId,
                LeaveTypeName = x.leaveType.Name,
                StartDate = x.leave.StartDate,
                EndDate = x.leave.EndDate,
                TotalDays = x.leave.TotalDays,
                Reason = x.leave.Reason,
                Status = x.leave.Status,
                RejectionReason = x.leave.RejectionReason,
                ReviewedByUserId = x.leave.ReviewedByUserId,
                ReviewedAt = x.leave.ReviewedAt,
                CreatedAt = x.leave.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<LeaveCalendarResponseDto> GetLeaveCalendarAsync(
        Guid currentUserId,
        int? year,
        int? month,
        Guid? employeeUserId,
        LeaveStatus? status,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(
            u => u.UserID == currentUserId && u.IsActive && !u.IsDeleted,
            cancellationToken);

        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        var indiaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        var indiaToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, indiaTimeZone));

        int resolvedYear = year ?? indiaToday.Year;
        int resolvedMonth = month ?? indiaToday.Month;

        if (resolvedMonth is < 1 or > 12)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Month must be between 1 and 12.");
        }

        if (resolvedYear is < 2000 or > 2100)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Year must be between 2000 and 2100.");
        }

        var monthStart = new DateOnly(resolvedYear, resolvedMonth, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        string statusFilter = (status ?? LeaveStatus.Approved).ToString();

        bool isAdmin = currentUser.RoleId == UserRole.Admin.ToId();
        bool isHR = currentUser.RoleId == UserRole.Hr.ToId();
        bool isManager = currentUser.RoleId == UserRole.Manager.ToId();

        var query = _mySqlDbContext.LeaveRequests
            .AsNoTracking()
            .Join(
                _mySqlDbContext.Users.AsNoTracking(),
                leave => leave.UserId,
                employee => employee.UserID,
                (leave, employee) => new { leave, employee })
            .Join(
                _mySqlDbContext.LeaveTypes.AsNoTracking(),
                x => x.leave.LeaveTypeId,
                leaveType => leaveType.LeaveTypeId,
                (x, leaveType) => new { x.leave, x.employee, leaveType })
            .Where(x =>
                x.employee.IsActive &&
                !x.employee.IsDeleted &&
                x.leave.Status == statusFilter &&
                x.leave.StartDate <= monthEnd &&
                x.leave.EndDate >= monthStart);

        if (employeeUserId.HasValue)
        {
            query = query.Where(x => x.employee.UserID == employeeUserId.Value);
        }

        if (isHR)
        {
            query = query.Where(x =>
                x.employee.UserID == currentUserId ||
                x.employee.RoleId == UserRole.Manager.ToId() ||
                x.employee.RoleId == UserRole.Developer.ToId());
        }
        else if (isManager)
        {
            query = query.Where(x =>
                x.employee.UserID == currentUserId ||
                (x.employee.RoleId == UserRole.Developer.ToId() && x.employee.ManagerId == currentUserId));
        }
        else if (!isAdmin)
        {
            query = query.Where(x => x.employee.UserID == currentUserId);
        }

        var rows = await query
            .OrderBy(x => x.employee.FullName)
            .ThenBy(x => x.leave.StartDate)
            .Select(x => new
            {
                x.employee.UserID,
                x.employee.FullName,
                x.employee.Email,
                x.leave.LeaveRequestId,
                x.leave.LeaveTypeId,
                LeaveTypeName = x.leaveType.Name,
                x.leave.StartDate,
                x.leave.EndDate,
                x.leave.Status,
                x.leave.Reason
            })
            .ToListAsync(cancellationToken);

        var items = new List<LeaveCalendarDayDto>();

        foreach (var row in rows)
        {
            var from = row.StartDate > monthStart ? row.StartDate : monthStart;
            var to = row.EndDate < monthEnd ? row.EndDate : monthEnd;

            for (var day = from; day <= to; day = day.AddDays(1))
            {
                items.Add(new LeaveCalendarDayDto
                {
                    UserId = row.UserID,
                    EmployeeName = row.FullName,
                    EmployeeEmail = row.Email,
                    LeaveDate = day,
                    LeaveRequestId = row.LeaveRequestId,
                    LeaveTypeId = row.LeaveTypeId,
                    LeaveTypeName = row.LeaveTypeName,
                    Status = row.Status,
                    Reason = row.Reason
                });
            }
        }

        items = items
            .OrderBy(x => x.LeaveDate)
            .ThenBy(x => x.EmployeeName)
            .ToList();

        return new LeaveCalendarResponseDto
        {
            Year = resolvedYear,
            Month = resolvedMonth,
            RangeStart = monthStart,
            RangeEnd = monthEnd,
            TotalDays = items.Count,
            Items = items
        };
    }

}
