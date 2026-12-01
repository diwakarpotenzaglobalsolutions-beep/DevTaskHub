namespace DevTaskHubBackend.Entities;

public class SystemSetting
{
    public static readonly Guid DefaultId = new("01a22bde-5e77-7000-8000-000000000001");

    public Guid SystemSettingId { get; set; } = DefaultId;

    public string PlatformName { get; set; } = "DevTaskHub";

    public string SupportEmail { get; set; } = "support@devtaskhub.example";

    public string? SupportPhone { get; set; }

    public string Currency { get; set; } = "INR";

    public int TrialDays { get; set; } = 14;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public Guid? UpdatedByPlatformAdminId { get; set; }
}
