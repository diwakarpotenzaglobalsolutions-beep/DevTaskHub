using System;
using System.Globalization;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace DevTaskHubBackend.Services;

public interface ISalaryManagementServices
{
    Task<bool> CreateSalaryStructureAsync(Guid currentUserID, CreateSalaryStructureDto createSalaryDto, CancellationToken cancellationToken = default);
    Task<bool> UpdateSalaryStructureAsync(Guid salaryStructureId, CreateSalaryStructureDto createSalaryDto, Guid CurrentUserID, CancellationToken cancellationToken = default);
    Task<List<EmployeeSalaryDto>> GetEmployeeSalariesAsync(Guid? userID, Guid CurrentUserID, CancellationToken cancellationToken = default);
    Task<SalaryCalculationResponseDto> CalculateSalaryAsync(CalculateSalaryDto dto, CancellationToken cancellationToken = default);
    Task<Guid> GenerateSalarySlipAsync(CalculateSalaryDto dto, CancellationToken cancellationToken = default);
    Task<List<EmployeeSalarySlipSummaryDto>> GetEmployeeSalarySlipsAsync(Guid userId, Guid currentUserId, CancellationToken cancellationToken = default);
    Task<SalarySlipDetailsDto> GetSalarySlipAsync(Guid salarySlipId, Guid currentUserId, CancellationToken cancellationToken = default);
    Task<List<SalarySlipListDto>> GetMySalarySlipsAsync(Guid currentUserId, CancellationToken cancellationToken = default);

    Task<(byte[] PdfBytes, string FileName)> DownloadSalarySlipAsync(Guid salarySlipId, Guid currentUserId, CancellationToken cancellationToken=default);

}

public class SalaryManagementServices : ISalaryManagementServices
{
    private const int StandardWorkingMinutesPerDay = 9 * 60;
    private readonly MySqlDbContext _mySqlDbContext;
    private readonly TimeProvider _timeProvider;
    private readonly IConfiguration _configuration;
    private static bool IsWeekend(DateOnly date) => date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private static decimal PayForMinutes(decimal monthlyAmount, long minutes, long monthlyMinutes) =>
        Math.Round(monthlyAmount * minutes / monthlyMinutes, 2, MidpointRounding.AwayFromZero);

    private static decimal MonthlyGross(EmployeeSalaryStructures structure) =>
        structure.BasicSalary + structure.HRA + structure.OtherAllowance;

    private static decimal MonthlyNet(EmployeeSalaryStructures structure) =>
        MonthlyGross(structure) - structure.ProvidentFund - structure.ProfessionalTax;

    public SalaryManagementServices(MySqlDbContext mySqlDbContext, IConfiguration configuration, TimeProvider? timeProvider = null)
    {
        _mySqlDbContext = mySqlDbContext;
        _configuration = configuration;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    private async Task<string> ResolveCompanyDisplayNameAsync(Guid userId, CancellationToken cancellationToken)
    {
        var projectName = await (
            from member in _mySqlDbContext.ProjectMembers.AsNoTracking()
            join project in _mySqlDbContext.Projects.AsNoTracking()
                on member.ProjectId equals project.ProjectId
            where member.UserId == userId && !project.IsDeleted
            orderby project.CreatedAt descending
            select project.ProjectName
        ).FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(projectName))
        {
            return projectName.Trim();
        }

        return _configuration.GetValue<string>("SalarySlip:CompanyNameFallback")?.Trim() ?? "DevTaskHub";
    }

    public async Task<bool> CreateSalaryStructureAsync(Guid currentUserID, CreateSalaryStructureDto createSalaryDto, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == currentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }
        if (createSalaryDto.BasicSalary <= 0)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Basic salary must be greater than zero.");
        }
        if (createSalaryDto.HRA < 0 || createSalaryDto.OtherAllowance < 0 || createSalaryDto.ProvidentFund < 0 || createSalaryDto.ProfessionalTax < 0)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Salary components cannot be negative.");
        }
        bool employeeExists = await _mySqlDbContext.Users.AsNoTracking().AnyAsync(u => u.UserID == createSalaryDto.UserId && u.IsActive && !u.IsDeleted, cancellationToken);
        if (!employeeExists)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Employee not found or inactive.");
        }
        bool activeStructureExists = await _mySqlDbContext.EmployeeSalaryStructures.AsNoTracking().AnyAsync(x => x.UserId == createSalaryDto.UserId && x.IsActive, cancellationToken);

        if (activeStructureExists)
        {
            throw new AppException(StatusCodes.Status409Conflict, "An active salary structure already exists.");
        }
        bool duplicateDate = await _mySqlDbContext.EmployeeSalaryStructures.AsNoTracking().AnyAsync(x => x.UserId == createSalaryDto.UserId && x.EffectiveFrom == createSalaryDto.EffectiveFrom, cancellationToken);

        if (duplicateDate)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Salary structure already exists for this effective date.");
        }

        var salaryStructure = new EmployeeSalaryStructures
        {
            EmployeeSalaryStructureId = Guid.CreateVersion7(),
            UserId = createSalaryDto.UserId,
            BasicSalary = createSalaryDto.BasicSalary,
            HRA = createSalaryDto.HRA,
            OtherAllowance = createSalaryDto.OtherAllowance,
            ProvidentFund = createSalaryDto.ProvidentFund,
            ProfessionalTax = createSalaryDto.ProfessionalTax,
            EffectiveFrom = createSalaryDto.EffectiveFrom,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _mySqlDbContext.EmployeeSalaryStructures.Add(salaryStructure);
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);
        return true;
    }


    public async Task<bool> UpdateSalaryStructureAsync(Guid salaryStructureId, CreateSalaryStructureDto createSalaryDto, Guid CurrentUserID, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == CurrentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }

        var salaryStructure = await _mySqlDbContext.EmployeeSalaryStructures.FirstOrDefaultAsync(s => s.EmployeeSalaryStructureId == salaryStructureId, cancellationToken);
        if (salaryStructure == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Salary structure not found.");
        }
        if (!salaryStructure.IsActive)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Inactive salary structure cannot be updated.");
        }
        if (salaryStructure.UserId != createSalaryDto.UserId)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Salary structure does not belong to the selected employee.");
        }
        bool employeeExists = await _mySqlDbContext.Users.AsNoTracking().AnyAsync(x => x.UserID == createSalaryDto.UserId && x.IsActive && !x.IsDeleted, cancellationToken);
        if (!employeeExists)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Employee not found or inactive.");
        }
        bool duplicateExists = await _mySqlDbContext.EmployeeSalaryStructures.AsNoTracking().AnyAsync(x => x.UserId == createSalaryDto.UserId &&
        x.EmployeeSalaryStructureId != salaryStructureId && x.EffectiveFrom == createSalaryDto.EffectiveFrom, cancellationToken
        );
        if (duplicateExists)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Salary structure already exists for this effective date.");
        }
        bool hasChanges =
            salaryStructure.BasicSalary != createSalaryDto.BasicSalary ||
            salaryStructure.HRA != createSalaryDto.HRA ||
            salaryStructure.OtherAllowance != createSalaryDto.OtherAllowance ||
            salaryStructure.ProvidentFund != createSalaryDto.ProvidentFund ||
            salaryStructure.ProfessionalTax != createSalaryDto.ProfessionalTax ||
            salaryStructure.EffectiveFrom != createSalaryDto.EffectiveFrom;
        if (!hasChanges)
        {
            return false;
        }
        bool salarySlipExists = await _mySqlDbContext.SalarySlips.AsNoTracking().AnyAsync(x => x.EmployeeSalaryStructureId == salaryStructureId, cancellationToken);
        if (salarySlipExists)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Salary structure is already used in salary slips.");
        }
        salaryStructure.BasicSalary = createSalaryDto.BasicSalary;
        salaryStructure.HRA = createSalaryDto.HRA;
        salaryStructure.OtherAllowance = createSalaryDto.OtherAllowance;
        salaryStructure.ProvidentFund = createSalaryDto.ProvidentFund;
        salaryStructure.ProfessionalTax = createSalaryDto.ProfessionalTax;
        salaryStructure.EffectiveFrom = createSalaryDto.EffectiveFrom;
        salaryStructure.UpdatedAt = DateTime.UtcNow;
        await _mySqlDbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<EmployeeSalaryDto>> GetEmployeeSalariesAsync(Guid? userID, Guid CurrentUserID, CancellationToken cancellationToken)
    {
        var currentUser = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == CurrentUserID && u.IsActive && !u.IsDeleted, cancellationToken);
        if (currentUser == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User not found or account is inactive/deleted.");
        }
        var query = _mySqlDbContext.EmployeeSalaryStructures.AsNoTracking().Join(_mySqlDbContext.Users.AsNoTracking(), salary => salary.UserId, employee => employee.UserID,
          (salary, employee) => new
          {
              salary,
              employee
          });
        if (userID.HasValue)
        {
            query = query.Where(x => x.salary.UserId == userID.Value);
        }
        return await query.OrderBy(x => x.employee.FullName).ThenByDescending(x => x.salary.EffectiveFrom)
       .Select(x => new EmployeeSalaryDto
       {
           EmployeeSalaryStructureId = x.salary.EmployeeSalaryStructureId,
           UserId = x.employee.UserID,
           EmployeeName = x.employee.FullName,
           EmployeeEmail = x.employee.Email,
           BasicSalary = x.salary.BasicSalary,
           HRA = x.salary.HRA,
           OtherAllowance = x.salary.OtherAllowance,
           ProvidentFund = x.salary.ProvidentFund,
           ProfessionalTax = x.salary.ProfessionalTax,
           GrossSalary = x.salary.BasicSalary + x.salary.HRA + x.salary.OtherAllowance,
           NetSalary = x.salary.BasicSalary + x.salary.HRA + x.salary.OtherAllowance - x.salary.ProvidentFund - x.salary.ProfessionalTax,
           EffectiveFrom = x.salary.EffectiveFrom,
           IsActive = x.salary.IsActive,
           CreatedAt = x.salary.CreatedAt,
       })
       .ToListAsync(cancellationToken);
    }

    public async Task<SalaryCalculationResponseDto> CalculateSalaryAsync(CalculateSalaryDto dto, CancellationToken cancellationToken)
    {

        var startDate = new DateOnly(dto.Year, dto.Month, 1);

        var monthEnd = new DateOnly(dto.Year, dto.Month, DateTime.DaysInMonth(dto.Year, dto.Month));

        var indiaTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

        var utcNow = _timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, indiaTimeZone).DateTime);

        if (startDate > today)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Salary cannot be calculated for a future month.");
        }

        bool isCurrentMonth = dto.Month == today.Month && dto.Year == today.Year;

        DateOnly endDate = isCurrentMonth ? today : monthEnd;

        var employee = await _mySqlDbContext.Users.AsNoTracking().FirstOrDefaultAsync(
                x => x.UserID == dto.UserId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);

        if (employee == null)
        {
            throw new AppException(
                StatusCodes.Status404NotFound,
                "Employee not found or inactive.");
        }
        var salaryStructure = await _mySqlDbContext
            .EmployeeSalaryStructures
            .AsNoTracking()
            .Where(x =>
                x.UserId == dto.UserId &&
                x.EffectiveFrom <= endDate)
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        if (salaryStructure == null)
        {
            throw new AppException(
                StatusCodes.Status404NotFound,
                "Salary structure not found for selected period.");
        }

        bool earlierStructureExists = await _mySqlDbContext
            .EmployeeSalaryStructures
            .AsNoTracking()
            .AnyAsync(
                x => x.UserId == dto.UserId &&
                     x.EffectiveFrom < salaryStructure.EffectiveFrom,
                cancellationToken);

        if (salaryStructure.EffectiveFrom > startDate &&
            earlierStructureExists)
        {
            throw new AppException(
                StatusCodes.Status400BadRequest,
                "Mid-month salary revisions are not supported yet.");
        }

        DateOnly calculationStartDate =
            salaryStructure.EffectiveFrom > startDate
                ? salaryStructure.EffectiveFrom
                : startDate;

        var attendances = await _mySqlDbContext.Attendances
            .AsNoTracking()
            .Where(x =>
                x.UserId == dto.UserId &&
                x.AttendanceDate >= calculationStartDate &&
                x.AttendanceDate <= endDate)
            .Select(x => new
            {
                x.AttendanceDate,
                x.CheckInTime,
                x.CheckOutTime,
                x.WorkingMinutes
            })
            .ToListAsync(cancellationToken);

        bool pendingLeaveExists = await _mySqlDbContext.LeaveRequests
            .AsNoTracking()
            .AnyAsync(
                x => x.UserId == dto.UserId &&
                     x.Status == LeaveStatus.Pending.ToString() &&
                     x.StartDate <= endDate &&
                     x.EndDate >= calculationStartDate,
                cancellationToken);

        if (pendingLeaveExists)
        {
            throw new AppException(
                StatusCodes.Status409Conflict,
                "Pending leave requests overlap the calculation period. Review them before salary calculation.");
        }

        var approvedLeaves = await _mySqlDbContext.LeaveRequests
            .AsNoTracking()
            .Join(
                _mySqlDbContext.LeaveTypes.AsNoTracking(),
                leave => leave.LeaveTypeId,
                leaveType => leaveType.LeaveTypeId,
                (leave, leaveType) => new
                {
                    leave,
                    leaveType
                })
            .Where(x =>
                x.leave.UserId == dto.UserId &&
                x.leave.Status == LeaveStatus.Approved.ToString() &&
                x.leave.StartDate <= endDate &&
                x.leave.EndDate >= calculationStartDate)
            .Select(x => new
            {
                x.leave.StartDate,
                x.leave.EndDate,
                x.leave.TotalDays,
                x.leave.LeaveRequestId,
                x.leaveType.IsPaid
            })
            .ToListAsync(cancellationToken);

        // Step 11: Prepare attendance dates
        var attendanceByDate = attendances
            .Where(x => x.CheckInTime.HasValue)
            .ToDictionary(x => x.AttendanceDate);

        var paidLeaveDates = new HashSet<DateOnly>();
        var unpaidLeaveDates = new HashSet<DateOnly>();

        foreach (var leave in approvedLeaves)
        {
            decimal calendarDays =
                leave.EndDate.DayNumber -
                leave.StartDate.DayNumber + 1;

            if (leave.TotalDays != calendarDays)
            {
                throw new AppException(
                    StatusCodes.Status400BadRequest,
                    "Half-day or custom leave durations are not supported in salary calculation yet.");
            }

            var from = leave.StartDate > calculationStartDate
                ? leave.StartDate
                : calculationStartDate;

            var to = leave.EndDate < endDate
                ? leave.EndDate
                : endDate;

            for (var date = from; date <= to; date = date.AddDays(1))
            {
                if (IsWeekend(date))
                    continue;

                if (attendanceByDate.ContainsKey(date) ||
                    paidLeaveDates.Contains(date) ||
                    unpaidLeaveDates.Contains(date))
                {
                    throw new AppException(
                        StatusCodes.Status409Conflict,
                        $"Conflicting attendance or leave found on {date:yyyy-MM-dd}.");
                }

                if (leave.IsPaid)
                    paidLeaveDates.Add(date);
                else
                    unpaidLeaveDates.Add(date);
            }
        }

        // Completed attendance earns pay even if the shift fell on a weekend.
        long workedMinutes = 0;
        foreach (var attendance in attendanceByDate.Values)
        {
            if (attendance.CheckInTime is DateTime checkIn && attendance.CheckOutTime is DateTime checkOut &&
                checkOut > checkIn && checkOut <= utcNow.UtcDateTime)
            {
                workedMinutes += attendance.WorkingMinutes > 0
                    ? attendance.WorkingMinutes
                    : (checkOut - checkIn).Ticks / TimeSpan.TicksPerMinute;
            }
        }

        int monthWorkingDays = 0;
        decimal workingDays = 0;
        decimal presentDays = 0;
        decimal absentDays = 0;

        for (var date = startDate;
             date <= monthEnd;
             date = date.AddDays(1))
        {
            if (IsWeekend(date))
                continue;
            monthWorkingDays++;

            if (date < calculationStartDate || date > endDate)
                continue;

            workingDays++;

            if (paidLeaveDates.Contains(date) ||
                unpaidLeaveDates.Contains(date))
            {
                continue;
            }

            if (attendanceByDate.ContainsKey(date))
            {
                presentDays++;
            }
            else if (date < today)
            {
                absentDays++;
            }
        }

        decimal paidLeaveDays = paidLeaveDates.Count;
        decimal unpaidLeaveDays = unpaidLeaveDates.Count;

        if (monthWorkingDays == 0)
        {
            throw new AppException(
                StatusCodes.Status400BadRequest,
                "No working days found for selected month.");
        }

        long monthWorkingMinutes = monthWorkingDays * StandardWorkingMinutesPerDay;
        long payableMinutes = workedMinutes + paidLeaveDates.Count * StandardWorkingMinutesPerDay;
        decimal basicSalary = PayForMinutes(salaryStructure.BasicSalary, payableMinutes, monthWorkingMinutes);
        decimal hra = PayForMinutes(salaryStructure.HRA, payableMinutes, monthWorkingMinutes);
        decimal otherAllowance = PayForMinutes(salaryStructure.OtherAllowance, payableMinutes, monthWorkingMinutes);
        decimal grossSalary = basicSalary + hra + otherAllowance;
        long deductionMinutes = Math.Min(payableMinutes, monthWorkingMinutes);
        decimal providentFund = PayForMinutes(salaryStructure.ProvidentFund, deductionMinutes, monthWorkingMinutes);
        decimal professionalTax = PayForMinutes(salaryStructure.ProfessionalTax, deductionMinutes, monthWorkingMinutes);
        decimal totalDeductions = providentFund + professionalTax;
        decimal netSalary = grossSalary - totalDeductions;

        if (netSalary < 0)
        {
            throw new AppException(
                StatusCodes.Status409Conflict,
                "Calculated deductions exceed gross salary. Payroll review is required.");
        }

        return new SalaryCalculationResponseDto
        {
            UserId = employee.UserID,
            EmployeeName = employee.FullName,

            EmployeeSalaryStructureId =
                salaryStructure.EmployeeSalaryStructureId,

            Month = dto.Month,
            Year = dto.Year,

            CalculatedThrough = endDate,
            StandardDailyMinutes = StandardWorkingMinutesPerDay,
            WorkedMinutes = workedMinutes,
            PayableMinutes = payableMinutes,
            HourlyRate = PayForMinutes(salaryStructure.BasicSalary + salaryStructure.HRA + salaryStructure.OtherAllowance,
                60, monthWorkingMinutes),

            WorkingDays = workingDays,
            PresentDays = presentDays,
            PaidLeaveDays = paidLeaveDays,
            UnpaidLeaveDays = unpaidLeaveDays,
            AbsentDays = absentDays,

            BasicSalary = basicSalary,
            HRA = hra,
            OtherAllowance = otherAllowance,
            GrossSalary = grossSalary,

            ProvidentFund = providentFund,
            ProfessionalTax = professionalTax,

            UnpaidDaysDeduction = 0m,
            TotalDeductions = totalDeductions,
            NetSalary = netSalary,
            TotalMonthlyGrossSalary = MonthlyGross(salaryStructure),
            TotalMonthlyNetSalary = MonthlyNet(salaryStructure)
        };
    }

    public async Task<Guid> GenerateSalarySlipAsync(CalculateSalaryDto dto, CancellationToken cancellationToken)
    {
        var salaryCalculation = await CalculateSalaryAsync(
            new CalculateSalaryDto
            {
                UserId = dto.UserId,
                Month = dto.Month,
                Year = dto.Year
            },
            cancellationToken);
        if (salaryCalculation.WorkingDays <= 0 && salaryCalculation.PayableMinutes == 0)
        {
            throw new AppException(
                StatusCodes.Status400BadRequest,
                "No completed working days found for salary generation.");
        }

        var strategy = _mySqlDbContext.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction =
                await _mySqlDbContext.Database.BeginTransactionAsync(
                    cancellationToken);

            bool salarySlipExists = await _mySqlDbContext.SalarySlips
                .AsNoTracking()
                .AnyAsync(
                    x => x.UserId == dto.UserId &&
                         x.Month == dto.Month &&
                         x.Year == dto.Year,
                    cancellationToken);

            if (salarySlipExists)
            {
                throw new AppException(StatusCodes.Status409Conflict, "Salary slip already exists for the selected month and year.");
            }

            var generatedAt = DateTime.UtcNow;
            var salarySlip = new SalarySlips
            {
                SalarySlipId = Guid.CreateVersion7(),
                UserId = dto.UserId,
                EmployeeSalaryStructureId = salaryCalculation.EmployeeSalaryStructureId,
                Month = dto.Month,
                Year = dto.Year,
                WorkingDays = salaryCalculation.WorkingDays,
                PresentDays = salaryCalculation.PresentDays,
                PaidLeaveDays = salaryCalculation.PaidLeaveDays,
                UnpaidLeaveDays = salaryCalculation.UnpaidLeaveDays,
                GrossSalary = salaryCalculation.GrossSalary,
                TotalDeductions = salaryCalculation.TotalDeductions,
                NetSalary = salaryCalculation.NetSalary,
                Status = SalarySlips.StatusBySalary,
                GeneratedAt = generatedAt,
                PublishedAt = generatedAt
            };

            await _mySqlDbContext.SalarySlips.AddAsync(
                salarySlip,
                cancellationToken);

            var salarySlipItems = new List<SalarySlipItems>
            {
            new()
            {
                SalarySlipItemId = Guid.CreateVersion7(),
                SalarySlipId = salarySlip.SalarySlipId,
                ItemName = "Basic Salary",
                ItemType = "Earning",
                Amount = salaryCalculation.BasicSalary
            },
            new()
            {
                SalarySlipItemId = Guid.CreateVersion7(),
                SalarySlipId = salarySlip.SalarySlipId,
                ItemName = "House Rent Allowance",
                ItemType = "Earning",
                Amount = salaryCalculation.HRA
            },
            new()
            {
                SalarySlipItemId = Guid.CreateVersion7(),
                SalarySlipId = salarySlip.SalarySlipId,
                ItemName = "Other Allowance",
                ItemType = "Earning",
                Amount = salaryCalculation.OtherAllowance
            },
            new()
            {
                SalarySlipItemId = Guid.CreateVersion7(),
                SalarySlipId = salarySlip.SalarySlipId,
                ItemName = "Provident Fund",
                ItemType = "Deduction",
                Amount = salaryCalculation.ProvidentFund
            },
            new()
            {
                SalarySlipItemId = Guid.CreateVersion7(),
                SalarySlipId = salarySlip.SalarySlipId,
                ItemName = "Professional Tax",
                ItemType = "Deduction",
                Amount = salaryCalculation.ProfessionalTax
            }
            };
            decimal totalEarnings = salarySlipItems
                .Where(x => x.ItemType == "Earning")
                .Sum(x => x.Amount);

            decimal totalDeductions = salarySlipItems
                .Where(x => x.ItemType == "Deduction")
                .Sum(x => x.Amount);

            if (totalEarnings != salarySlip.GrossSalary ||
                totalDeductions != salarySlip.TotalDeductions ||
                totalEarnings - totalDeductions != salarySlip.NetSalary)
            {
                throw new AppException(
                    StatusCodes.Status409Conflict,
                    "Salary item totals do not match the calculated salary.");
            }
            await _mySqlDbContext.SalarySlipItems.AddRangeAsync(
                salarySlipItems,
                cancellationToken);

            await _mySqlDbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return salarySlip.SalarySlipId;
        });
    }

    private async Task<bool> CanManageSalarySlipsAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        var roleId = await _mySqlDbContext.Users.AsNoTracking()
            .Where(user => user.UserID == currentUserId && user.IsActive && !user.IsDeleted)
            .Select(user => (Guid?)user.RoleId)
            .FirstOrDefaultAsync(cancellationToken);

        if (roleId == null)
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User is inactive or not authorized.");
        }

        return roleId == UserRole.Admin.ToId() || roleId == UserRole.Hr.ToId();
    }

    public async Task<List<EmployeeSalarySlipSummaryDto>> GetEmployeeSalarySlipsAsync(Guid userId, Guid currentUserId, CancellationToken cancellationToken)
    {
        if (!await CanManageSalarySlipsAsync(currentUserId, cancellationToken))
        {
            throw new AppException(StatusCodes.Status403Forbidden, "User is not authorized to view employee salary slips.");
        }

        if (userId == Guid.Empty)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Employee ID is required.");
        }

        return await _mySqlDbContext.SalarySlips.AsNoTracking()
            .Where(slip => slip.UserId == userId)
            .OrderByDescending(slip => slip.Year)
            .ThenByDescending(slip => slip.Month)
            .Select(slip => new EmployeeSalarySlipSummaryDto(slip.SalarySlipId, slip.Month, slip.Year, slip.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<SalarySlipDetailsDto> GetSalarySlipAsync(Guid salarySlipId, Guid currentUserId, CancellationToken cancellationToken)
    {
        bool isAdminOrHr = await CanManageSalarySlipsAsync(currentUserId, cancellationToken);
        var salarySlip = await _mySqlDbContext.SalarySlips.AsNoTracking()
            .Join(_mySqlDbContext.Users.AsNoTracking(), slip => slip.UserId, user => user.UserID,
                (slip, user) => new { slip, user })
            .Join(_mySqlDbContext.EmployeeSalaryStructures.AsNoTracking(),
                x => x.slip.EmployeeSalaryStructureId,
                structure => structure.EmployeeSalaryStructureId,
                (x, structure) => new { x.slip, x.user, structure })
            .Where(x => x.slip.SalarySlipId == salarySlipId &&
                        (isAdminOrHr || (x.slip.UserId == currentUserId && x.slip.Status == SalarySlips.StatusBySalary)))
            .Select(x => new SalarySlipDetailsDto
            {
                SalarySlipId = x.slip.SalarySlipId,
                UserId = x.slip.UserId,
                EmployeeName = x.user.FullName,
                EmployeeEmail = x.user.Email,
                EmployeeSalaryStructureId = x.slip.EmployeeSalaryStructureId,
                Month = x.slip.Month,
                Year = x.slip.Year,
                WorkingDays = x.slip.WorkingDays,
                PresentDays = x.slip.PresentDays,
                PaidLeaveDays = x.slip.PaidLeaveDays,
                UnpaidLeaveDays = x.slip.UnpaidLeaveDays,
                GrossSalary = x.slip.GrossSalary,
                TotalDeductions = x.slip.TotalDeductions,
                NetSalary = x.slip.NetSalary,
                TotalMonthlyGrossSalary = x.structure.BasicSalary + x.structure.HRA + x.structure.OtherAllowance,
                TotalMonthlyNetSalary = x.structure.BasicSalary + x.structure.HRA + x.structure.OtherAllowance
                    - x.structure.ProvidentFund - x.structure.ProfessionalTax,
                Status = x.slip.Status,
                GeneratedAt = x.slip.GeneratedAt,
                PublishedAt = x.slip.PublishedAt
            }).FirstOrDefaultAsync(cancellationToken);

        if (salarySlip == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Salary slip not found or not accessible.");
        }

        salarySlip.CompanyName = await ResolveCompanyDisplayNameAsync(salarySlip.UserId, cancellationToken);
        salarySlip.Items = await _mySqlDbContext.SalarySlipItems.AsNoTracking().Where(x => x.SalarySlipId == salarySlipId).OrderBy(x => x.ItemType).ThenBy(x => x.ItemName).Select(x => new SalarySlipItemDto
        {
            SalarySlipItemId = x.SalarySlipItemId,
            ItemName = x.ItemName,
            ItemType = x.ItemType,
            Amount = x.Amount
        }).ToListAsync(cancellationToken);

        return salarySlip;
    }
    public async Task<List<SalarySlipListDto>> GetMySalarySlipsAsync(Guid currentUserId, CancellationToken cancellationToken)
    {
        var salarySlips = await _mySqlDbContext.SalarySlips.AsNoTracking()
            .Join(_mySqlDbContext.EmployeeSalaryStructures.AsNoTracking(),
                slip => slip.EmployeeSalaryStructureId,
                structure => structure.EmployeeSalaryStructureId,
                (slip, structure) => new { slip, structure })
            .Where(x => x.slip.UserId == currentUserId && x.slip.Status == SalarySlips.StatusBySalary)
            .OrderByDescending(x => x.slip.Year)
            .ThenByDescending(x => x.slip.Month)
            .Select(x => new SalarySlipListDto
            {
                SalarySlipId = x.slip.SalarySlipId,
                UserId = x.slip.UserId,
                Month = x.slip.Month,
                Year = x.slip.Year,
                GrossSalary = x.slip.GrossSalary,
                TotalDeductions = x.slip.TotalDeductions,
                NetSalary = x.slip.NetSalary,
                TotalMonthlyGrossSalary = x.structure.BasicSalary + x.structure.HRA + x.structure.OtherAllowance,
                TotalMonthlyNetSalary = x.structure.BasicSalary + x.structure.HRA + x.structure.OtherAllowance
                    - x.structure.ProvidentFund - x.structure.ProfessionalTax,
                Status = x.slip.Status,
                GeneratedAt = x.slip.GeneratedAt,
                PublishedAt = x.slip.PublishedAt
            })
            .ToListAsync(cancellationToken);

        return salarySlips;
    }



    public async Task<(byte[] PdfBytes, string FileName)> DownloadSalarySlipAsync(Guid salarySlipId, Guid currentUserId, CancellationToken cancellationToken)
    {

        var salarySlip = await GetSalarySlipAsync(salarySlipId, currentUserId, cancellationToken);
        if (salarySlip.Items.Count == 0)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Salary slip items are not available.");
        }

        var earnings = salarySlip.Items.Where(x => x.ItemType == "Earning").ToList();

        var deductions = salarySlip.Items.Where(x => x.ItemType == "Deduction").ToList();

        var culture = CultureInfo.GetCultureInfo("en-IN");

        string FormatAmount(decimal amount) => $"INR {amount.ToString("N2", culture)}";

        string monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(salarySlip.Month);

        string salaryPeriod = $"{monthName} {salarySlip.Year}";

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(35);
                page.DefaultTextStyle(x => x.FontSize(10));
                page.Header().Column(column =>
                {
                    column.Item()
                        .AlignCenter()
                        .Text(string.IsNullOrWhiteSpace(salarySlip.CompanyName) ? "DevTaskHub" : salarySlip.CompanyName)
                        .FontSize(16)
                        .Bold();
                    column.Item().PaddingTop(4).AlignCenter().Text("SALARY SLIP").FontSize(20).Bold();
                    column.Item()
                        .PaddingTop(5)
                        .AlignCenter()
                        .Text(salaryPeriod)
                        .FontSize(12);
                    column.Item().PaddingTop(12).LineHorizontal(1);
                });
                page.Content().PaddingVertical(15).Column(column =>
                {
                    column.Spacing(15);
                    column.Item().Text("Employee Details")
                        .FontSize(13)
                        .Bold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Cell().Text($"Name: {salarySlip.EmployeeName}");
                        table.Cell().Text($"Email: {salarySlip.EmployeeEmail}");

                        table.Cell().PaddingTop(6)
                            .Text($"Month: {salaryPeriod}");

                        table.Cell().PaddingTop(6)
                            .Text($"Status: {salarySlip.Status}");
                    });
                    column.Item().Text("Salary Summary")
                        .FontSize(13)
                        .Bold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Cell().Text("Total Salary (Monthly Package — Gross)");
                        table.Cell().AlignRight().Text(FormatAmount(salarySlip.TotalMonthlyGrossSalary)).Bold();
                        table.Cell().PaddingTop(6).Text("Total Salary (Monthly Package — Net)");
                        table.Cell().PaddingTop(6).AlignRight().Text(FormatAmount(salarySlip.TotalMonthlyNetSalary)).Bold();
                        table.Cell().PaddingTop(6).Text("Gross Salary (This Period)");
                        table.Cell().PaddingTop(6).AlignRight().Text(FormatAmount(salarySlip.GrossSalary));
                        table.Cell().PaddingTop(6).Text("Net Salary (This Period)");
                        table.Cell().PaddingTop(6).AlignRight().Text(FormatAmount(salarySlip.NetSalary)).Bold();
                    });
                    column.Item().Text("Attendance Summary")
                        .FontSize(13)
                        .Bold();

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn();
                            columns.RelativeColumn();
                        });

                        table.Cell().Text($"Working Days: {salarySlip.WorkingDays}");
                        table.Cell().Text($"Present Days: {salarySlip.PresentDays}");
                        table.Cell().PaddingTop(6).Text($"Paid Leave: {salarySlip.PaidLeaveDays}");
                        table.Cell().PaddingTop(6).Text($"Unpaid Leave: {salarySlip.UnpaidLeaveDays}");
                    });
                    column.Item().Text("Earnings").FontSize(13).Bold();
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("Description").Bold();
                            header.Cell().AlignRight().Text("Amount").Bold();
                        });

                        foreach (var item in earnings)
                        {
                            table.Cell().PaddingVertical(4).Text(item.ItemName);
                            table.Cell().PaddingVertical(4).AlignRight().Text(FormatAmount(item.Amount));
                        }

                        table.Cell().PaddingTop(8).Text("Gross Salary").Bold();
                        table.Cell().PaddingTop(8).AlignRight().Text(FormatAmount(salarySlip.GrossSalary)).Bold();
                    });

                    column.Item().Text("Deductions").FontSize(13).Bold();

                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Text("Description").Bold();
                            header.Cell().AlignRight().Text("Amount").Bold();
                        });

                        foreach (var item in deductions)
                        {
                            table.Cell().PaddingVertical(4)
                                .Text(item.ItemName);

                            table.Cell().PaddingVertical(4)
                                .AlignRight()
                                .Text(FormatAmount(item.Amount));
                        }

                        table.Cell().PaddingTop(8)
                            .Text("Total Deductions").Bold();

                        table.Cell().PaddingTop(8)
                            .AlignRight()
                            .Text(FormatAmount(salarySlip.TotalDeductions))
                            .Bold();
                    });

                    // Net salary
                    column.Item()
                        .Border(1)
                        .Padding(12)
                        .Row(row =>
                        {
                            row.RelativeItem()
                                .Text("NET SALARY")
                                .FontSize(14)
                                .Bold();

                            row.RelativeItem()
                                .AlignRight()
                                .Text(FormatAmount(salarySlip.NetSalary))
                                .FontSize(14)
                                .Bold();
                        });

                    column.Item()
                        .AlignCenter()
                        .Text("This is a system-generated salary slip.")
                        .FontSize(9);
                });

                page.Footer()
                    .AlignCenter()
                    .Text($"Salary Slip ID: {salarySlip.SalarySlipId}")
                    .FontSize(8);
            });
        });

        
        byte[] pdfBytes = document.GeneratePdf();

        
        string fileName =
            $"SalarySlip_{salarySlip.Year}_{salarySlip.Month:D2}_{salarySlip.SalarySlipId:N}.pdf";

        return (pdfBytes, fileName);
    }
}
