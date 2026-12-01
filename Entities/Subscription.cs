namespace DevTaskHubBackend.Entities;

public class Subscription
{
    public const string Active = "Active";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";
    public static readonly string[] Statuses = [Active, Expired, Cancelled];

    public static DateOnly EndOn(DateOnly startsOn, int months) => startsOn.AddMonths(months).AddDays(-1);

    public Guid SubscriptionId { get; set; } = Guid.CreateVersion7();

    public Guid CompanyId { get; set; }

    public Guid? SubscriptionPlanId { get; set; }

    public string PlanName { get; set; } = string.Empty;

    public decimal Amount { get; set; }

    public int EmployeeLimit { get; set; }

    public DateOnly StartsOn { get; set; }

    public DateOnly EndsOn { get; set; }

    public string Status { get; set; } = Active;

    public string? Notes { get; set; }

    public Guid CreatedByPlatformAdminId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
