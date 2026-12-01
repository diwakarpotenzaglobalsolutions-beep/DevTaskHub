namespace DevTaskHubBackend.Entities;

public class LeaveRequests : BaseEntity, ICompanyScoped
{
    public Guid CompanyId { get; set; }

    public Guid LeaveRequestId { get; set; }

    public Guid UserId { get; set; }

    public Guid LeaveTypeId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public decimal TotalDays { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending";

    public Guid? ReviewedByUserId { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public string? RejectionReason { get; set; }
    public User User { get; set; } = null!;

    public LeaveTypes LeaveType { get; set; } = null!;

    public User? ReviewedByUser { get; set; }
}


