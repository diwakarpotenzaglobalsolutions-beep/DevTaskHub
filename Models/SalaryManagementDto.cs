using System;

namespace DevTaskHubBackend.Models;

 using System.ComponentModel.DataAnnotations;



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
