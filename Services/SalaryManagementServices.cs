using System;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Services;

public interface ISalaryManagementServices
{
    Task<bool> CreateSalaryStructureAsync(Guid currentUserID, CreateSalaryStructureDto createSalaryDto, CancellationToken cancellationToken=default);
}

public class SalaryManagementServices : ISalaryManagementServices
{
    private readonly MySqlDbContext _mySqlDbContext;

    public SalaryManagementServices(MySqlDbContext mySqlDbContext)
    {
        _mySqlDbContext = mySqlDbContext;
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
}
