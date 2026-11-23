namespace DevTaskHubBackend.Entities;

public class SalarySlipItems
{
    public Guid SalarySlipItemId { get; set; }
    public Guid SalarySlipId { get; set; }

    public string ItemName { get; set; } = string.Empty;
    public string ItemType { get; set; } = string.Empty;
    public decimal Amount { get; set; }

    public SalarySlips? SalarySlip { get; set; }
}
