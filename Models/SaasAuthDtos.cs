using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DevTaskHubBackend.Models;

public sealed class PlatformLoginDto
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;
    [Required, StringLength(100)]
    public string Password { get; set; } = string.Empty;
    [RegularExpression("^[0-9]{6}$")]
    public string? AuthenticatorCode { get; set; }
}

public sealed class CompanyRegistrationDto
{
    public const string CodePattern = "^[A-Za-z0-9][A-Za-z0-9_-]{1,49}$";
    public const string PasswordPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*[0-9])(?=.*[^a-zA-Z0-9]).+$";

    [Required, StringLength(150)]
    public string CompanyName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)]
    public string CompanyEmail { get; set; } = string.Empty;
    [Required, RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string PhoneNumber { get; set; } = string.Empty;
    [Required, StringLength(120)]
    public string AdminFullName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)]
    public string AdminEmail { get; set; } = string.Empty;
    [Required, StringLength(100, MinimumLength = 12), RegularExpression(PasswordPattern)]
    public string Password { get; set; } = string.Empty;
}

public sealed class ResendCompanyVerificationDto
{
    [Required, StringLength(50), RegularExpression(CompanyRegistrationDto.CodePattern)]
    public string CompanyCode { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)]
    public string CompanyEmail { get; set; } = string.Empty;
}

public sealed class VerifyCompanyEmailDto
{
    [Required, StringLength(50), RegularExpression(CompanyRegistrationDto.CodePattern)]
    public string CompanyCode { get; set; } = string.Empty;
    [Required, RegularExpression("^[A-Za-z0-9_-]{43}$")]
    public string Token { get; set; } = string.Empty;
}

public sealed class VerifyLoginAuthenticatorDto
{
    [Required, StringLength(50), RegularExpression(CompanyRegistrationDto.CodePattern)]
    public string CompanyCode { get; set; } = string.Empty;
    [Required, RegularExpression("^[A-Za-z0-9_-]{43}$")]
    public string ChallengeToken { get; set; } = string.Empty;
    [Required, RegularExpression("^[0-9]{6}$")]
    public string AuthenticatorCode { get; set; } = string.Empty;
}

public sealed class PlatformCreateCompanyDto
{
    [Required, StringLength(150)]
    public string CompanyName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)]
    public string CompanyEmail { get; set; } = string.Empty;
    [RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string? PhoneNumber { get; set; }
    [Required, StringLength(120)]
    public string AdminFullName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)]
    public string AdminEmail { get; set; } = string.Empty;
    [RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string? PrimaryColor { get; set; }
    [RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string? SecondaryColor { get; set; }
}

public sealed record PlatformCreatedCompanyDto(Guid CompanyId, string CompanyCode, string AdminEmail, string TemporaryPassword);

public sealed class UpdateMyCompanyDto
{
    [Required, StringLength(150)]
    public string CompanyName { get; set; } = string.Empty;
    [RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string? PhoneNumber { get; set; }
    [RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string? PrimaryColor { get; set; }
    [RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string? SecondaryColor { get; set; }
}

public sealed class UpdatePlatformCompanyDto
{
    [Required, StringLength(150)]
    public string CompanyName { get; set; } = string.Empty;
    [RegularExpression(@"^\+?[0-9]{7,15}$")]
    public string? PhoneNumber { get; set; }
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string PrimaryColor { get; set; } = string.Empty;
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")]
    public string SecondaryColor { get; set; } = string.Empty;
}

public sealed class UpdateCompanyStatusDto
{
    [Required]
    public bool? IsActive { get; set; }
}

public sealed class CompanySearchDto
{
    [StringLength(150)]
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
    [Range(1, 100_000)]
    public int Page { get; set; } = 1;
    [Range(1, 100)]
    public int PageSize { get; set; } = 25;
}

public sealed record CompanyResponseDto(Guid CompanyId, string CompanyName, string CompanyCode, string Email,
    string? PhoneNumber, bool IsActive, string PrimaryColor, string SecondaryColor, string? LogoUrl);

public sealed record CompanySubscriptionViewDto(bool HasSubscription, string? Message, string? PlanName,
    DateOnly? StartsOn, DateOnly? EndsOn, string? SupportPhone, bool OnTrial, DateOnly? TrialEndsOn);

public sealed record PlatformCompanyDto(Guid CompanyId, string CompanyName, string CompanyCode, string Email,
    bool IsActive, DateTime CreatedAt, int EmployeeCount, string? PhoneNumber, string PrimaryColor, string SecondaryColor);

public sealed record PlatformLoginResponseDto(Guid PlatformAdminId, string FullName, string Token, DateTime ExpiresAt);
public sealed record CompanyRegistrationResponseDto(
    Guid CompanyId,
    string CompanyCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DevelopmentVerificationToken = null);
