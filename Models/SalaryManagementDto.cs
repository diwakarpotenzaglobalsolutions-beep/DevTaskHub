using System;

namespace DevTaskHubBackend.Models;

 using System.ComponentModel.DataAnnotations;
using DevTaskHubBackend.Entities;

public class CreateSalaryStructureDto
{
    [Required(ErrorMessage = "User ID is required.")]
    public Guid UserId { get; set; }

    [Range(0, (double)decimal.MaxValue, ErrorMessage = "Basic salary cannot be negative.")]
    public decimal BasicSalary { get; set; }

    [Range(0, (double)decimal.MaxValue, ErrorMessage = "HRA cannot be negative.")]
    public decimal HRA { get; set; }

    [Range(0, (double)decimal.MaxValue, ErrorMessage = "Other allowance cannot be negative.")]
    public decimal OtherAllowance { get; set; }

    [Range(0, (double)decimal.MaxValue, ErrorMessage = "Provident fund cannot be negative.")]
    public decimal ProvidentFund { get; set; }

    [Range(0, (double)decimal.MaxValue, ErrorMessage = "Professional tax cannot be negative.")]
    public decimal ProfessionalTax { get; set; }

    [Required(ErrorMessage = "Effective date is required.")]
    public DateOnly EffectiveFrom { get; set; }
}


public class EmployeeSalaryDto:BaseEntity
{
    public Guid EmployeeSalaryStructureId { get; set; }
    public Guid UserId { get; set; }

    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;

    public decimal BasicSalary { get; set; }
    public decimal HRA { get; set; }
    public decimal OtherAllowance { get; set; }
    public decimal ProvidentFund { get; set; }
    public decimal ProfessionalTax { get; set; }

    public decimal GrossSalary { get; set; }
    public decimal NetSalary { get; set; }

    public DateOnly EffectiveFrom { get; set; }
    public bool IsActive { get; set; }
}

 

public class CalculateSalaryDto
{
    [Required]
    public Guid UserId { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }

    [Range(2000, 2100)]
    public int Year { get; set; }
}
 

public class SalaryCalculationResponseDto
{
    public Guid UserId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;

    public Guid EmployeeSalaryStructureId { get; set; }

    public int Month { get; set; }
    public int Year { get; set; }

    public DateOnly CalculatedThrough { get; set; }
    public int StandardDailyMinutes { get; set; }
    public long WorkedMinutes { get; set; }
    public long PayableMinutes { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal WorkingDays { get; set; }
    public decimal PresentDays { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }
    public decimal AbsentDays { get; set; }

    public decimal BasicSalary { get; set; }
    public decimal HRA { get; set; }
    public decimal OtherAllowance { get; set; }

    public decimal GrossSalary { get; set; }

    public decimal ProvidentFund { get; set; }
    public decimal ProfessionalTax { get; set; }
    public decimal UnpaidDaysDeduction { get; set; }

    public decimal TotalDeductions { get; set; }
    public decimal NetSalary { get; set; }

    public decimal TotalMonthlyGrossSalary { get; set; }
    public decimal TotalMonthlyNetSalary { get; set; }
}

public sealed record EmployeeSalarySlipSummaryDto(Guid SalarySlipId, int Month, int Year, string Status);

public class SalarySlipDetailsDto
{
    public Guid SalarySlipId { get; set; }
    public Guid UserId { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public string EmployeeEmail { get; set; } = string.Empty;

    public Guid EmployeeSalaryStructureId { get; set; }

    public int Month { get; set; }
    public int Year { get; set; }

    public decimal WorkingDays { get; set; }
    public decimal PresentDays { get; set; }
    public decimal PaidLeaveDays { get; set; }
    public decimal UnpaidLeaveDays { get; set; }

    public decimal GrossSalary { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetSalary { get; set; }

    public decimal TotalMonthlyGrossSalary { get; set; }
    public decimal TotalMonthlyNetSalary { get; set; }
    public string CompanyName { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;
    public DateTime GeneratedAt { get; set; }
    public DateTime? PublishedAt { get; set; }

    public List<SalarySlipItemDto> Items { get; set; } = new();
}

public class SalarySlipItemDto
{
    public Guid SalarySlipItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}


 

public class SalarySlipListDto
{
    public Guid SalarySlipId { get; set; }

    public Guid UserId { get; set; }

    public int Month { get; set; }
    public int Year { get; set; }

    public decimal GrossSalary { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetSalary { get; set; }

    public decimal TotalMonthlyGrossSalary { get; set; }
    public decimal TotalMonthlyNetSalary { get; set; }

    public string Status { get; set; } = string.Empty;

    public DateTime GeneratedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
}
