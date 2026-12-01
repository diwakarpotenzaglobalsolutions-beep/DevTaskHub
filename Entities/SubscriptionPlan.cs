namespace DevTaskHubBackend.Entities;

public class SubscriptionPlan
{
    public static readonly int[] Durations = [6, 12, 24, 60];

    public Guid SubscriptionPlanId { get; set; } = Guid.CreateVersion7();

    public string PlanName { get; set; } = string.Empty;

    public int DurationMonths { get; set; }

    public decimal Amount { get; set; }

    public int EmployeeLimit { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid CreatedByPlatformAdminId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public static string DurationLabel(int months) => months switch
    {
        6 => "6 Months",
        12 => "1 Year",
        24 => "2 Years",
        60 => "5 Years",
        _ => $"{months} Months"
    };
}
