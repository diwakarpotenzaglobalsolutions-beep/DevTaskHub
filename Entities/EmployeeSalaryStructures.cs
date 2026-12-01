namespace DevTaskHubBackend.Entities;

public class EmployeeSalaryStructures : ICompanyScoped
{
    public Guid CompanyId { get; set; }

    public Guid EmployeeSalaryStructureId { get; set; }
    public Guid UserId { get; set; }

    public decimal BasicSalary { get; set; }
    public decimal HRA { get; set; }
    public decimal OtherAllowance { get; set; }
    public decimal ProvidentFund { get; set; }
    public decimal ProfessionalTax { get; set; }

    public DateOnly EffectiveFrom { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public User? User { get; set; }
}
