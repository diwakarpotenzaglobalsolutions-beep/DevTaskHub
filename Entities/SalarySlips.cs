namespace DevTaskHubBackend.Entities;

public class SalarySlips : ICompanyScoped
{
    public Guid CompanyId { get; set; }

    public const string StatusBySalary = "Published";

    public Guid SalarySlipId { get; set; }
    public Guid UserId { get; set; }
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

    public string Status { get; set; } = StatusBySalary;
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }

    public User? User { get; set; }
    public EmployeeSalaryStructures? EmployeeSalaryStructure { get; set; }
}
