namespace DevTaskHubBackend.Entities;

public class Companies
{
    public Guid CompanyId { get; set; } = Guid.CreateVersion7();

    public string CompanyName { get; set; } = string.Empty;

    public string CompanyCode { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string PrimaryColor { get; set; } = "#1D4ED8";

    public string SecondaryColor { get; set; } = "#F59E0B";

    public byte[]? LogoContent { get; set; }

    public string? LogoContentType { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
    public DateTime? EmailVerifiedAt { get; set; }
    public string? VerificationTokenHash { get; set; }
    public DateTime? VerificationExpiresAt { get; set; }
    public DateTime? VerificationSentAt { get; set; }
    public long AuthVersion { get; set; }
}
