namespace DevTaskHubBackend.Entities;

public class SystemAdminProfile
{
    public Guid SystemAdminProfileId { get; set; } = Guid.CreateVersion7();

    public Guid PlatformAdminId { get; set; }

    public string? PhoneNumber { get; set; }

    public string? Designation { get; set; }

    public string? Address { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
