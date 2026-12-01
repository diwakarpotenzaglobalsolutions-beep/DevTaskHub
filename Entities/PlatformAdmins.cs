namespace DevTaskHubBackend.Entities;

public class PlatformAdmins
{
    public Guid PlatformAdminId { get; set; } = Guid.CreateVersion7();

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
    public string? TotpSecretProtected { get; set; }
    public long? LastTotpStep { get; set; }
    public DateTime? NextMfaAttemptAt { get; set; }
}
