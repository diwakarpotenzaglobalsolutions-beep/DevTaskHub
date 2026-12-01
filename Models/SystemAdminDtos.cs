using System.ComponentModel.DataAnnotations;

namespace DevTaskHubBackend.Models;

public sealed class AddSystemAdminDto
{
    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 12), RegularExpression(CompanyRegistrationDto.PasswordPattern)]
    public string Password { get; set; } = string.Empty;

    [RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string? PhoneNumber { get; set; }

    [StringLength(80)]
    public string? Designation { get; set; }
}

public sealed record SystemAdminDto(Guid PlatformAdminId, string FullName, string Email, string? PhoneNumber,
    string? Designation, bool IsActive, DateTime CreatedAt);

public sealed class UpdateSystemAdminProfileDto
{
    [Required, StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string? PhoneNumber { get; set; }

    [StringLength(80)]
    public string? Designation { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }
}

public sealed record SystemAdminProfileDto(Guid PlatformAdminId, string FullName, string Email, string? PhoneNumber,
    string? Designation, string? Address, bool IsActive, bool AuthenticatorEnabled);

public sealed class UpdateSystemSettingsDto
{
    [Required, StringLength(120)]
    public string PlatformName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string SupportEmail { get; set; } = string.Empty;

    [RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string? SupportPhone { get; set; }

    [Required, StringLength(3, MinimumLength = 3), RegularExpression("^[A-Za-z]{3}$")]
    public string Currency { get; set; } = "INR";

    [Range(0, 365)]
    public int TrialDays { get; set; }
}

public sealed record SystemSettingsDto(string PlatformName, string SupportEmail, string? SupportPhone, string Currency,
    int TrialDays, DateTime? UpdatedAt);

public class AddSubscriptionPlanDto
{
    [Required, StringLength(50)]
    public string PlanName { get; set; } = string.Empty;

    [Required]
    public int? DurationMonths { get; set; }

    [Range(0, 99999999)]
    public decimal Amount { get; set; }

    [Range(0, 100_000)]
    public int EmployeeLimit { get; set; }
}

public sealed class UpdateSubscriptionPlanDto : AddSubscriptionPlanDto
{
    [Required]
    public bool? IsActive { get; set; }
}

public sealed record SubscriptionPlanDto(Guid SubscriptionPlanId, string PlanName, int DurationMonths, string DurationLabel,
    decimal Amount, int EmployeeLimit, bool IsActive);

public class AddSubscriptionDto
{
    [Required]
    public Guid CompanyId { get; set; }

    [Required]
    public Guid? SubscriptionPlanId { get; set; }

    public DateOnly? StartsOn { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}

public sealed class UpdateSubscriptionDto : AddSubscriptionDto
{
    [Required, StringLength(20)]
    public string Status { get; set; } = Entities.Subscription.Active;
}

public sealed class SubscriptionSearchDto
{
    public Guid? CompanyId { get; set; }

    [StringLength(20)]
    public string? Status { get; set; }

    [Range(1, 100_000)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 25;
}

public sealed record SubscriptionDto(Guid SubscriptionId, Guid CompanyId, string CompanyName, string CompanyCode,
    string PlanName, decimal Amount, int EmployeeLimit, DateOnly StartsOn, DateOnly EndsOn, string Status,
    string? Notes, DateTime CreatedAt);

public sealed record CompanyAdminAuthenticatorDto(Guid UserId, Guid CompanyId, string CompanyCode, string CompanyName,
    string FullName, string Email, bool IsActive, bool AuthenticatorEnabled);
