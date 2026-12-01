using System;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using DevTaskHubBackend.Entities;

namespace DevTaskHubBackend.Models;

public class AuthDto
{
    public  string  FullName { get; set; }=string.Empty;
    public  string  Email { get; set; }=string.Empty;
    public  string  PhoneNumber { get; set; }=string.Empty;
    public  string  Password { get; set; }=string.Empty;
}


public class RegisterRequestDto
{
    [Required(ErrorMessage = "Full name is required.")]

    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Phone number is required.")]
    [RegularExpression(@"^[0-9]{10}$", ErrorMessage = "Phone number must contain exactly 10 digits.")]

    public string PhoneNumber { get; set; } = string.Empty;


    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).+$",ErrorMessage = "Password must contain uppercase, lowercase, number and special character.")]
    public string Password { get; set; } = string.Empty;
}

public class RegisterResponseDto : BaseEntity
{
    public Guid UserId { get; set; }
    public string Role { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
}

public class RefreshTokenDto
{
    [Required]
    [StringLength(128)]
    public string RefreshToken { get; set; } = string.Empty;
}

public class LoginResponseDto : RegisterResponseDto
{
    public string? ManagerName { get; set; }
    public string PrimaryColor { get; set; } = string.Empty;
    public string SecondaryColor { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public bool HasSubscription { get; set; }
    public bool OnTrial { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? TrialEndsOn { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubscriptionMessage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SubscriptionPlan { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? SubscriptionEndsOn { get; set; }
    public string Token { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChallengeToken { get; set; }
}


public class LoginDto
{
    [Required, StringLength(50), RegularExpression(CompanyRegistrationDto.CodePattern)]
    public string CompanyCode { get; set; } = string.Empty;

    [Required(ErrorMessage ="Email is required")]
    [EmailAddress(ErrorMessage ="Please enter valid email address")]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage ="Passowrd is required.")]
    [StringLength(100)]
    public string Password { get; set; } = string.Empty;

  [RegularExpression(@"^\d{6}$", ErrorMessage = "Authenticator code must be 6 digits.")]
    public string? AuthenticatorCode { get; set; }
}

public class EnableAuthenticatorDto
{
    [Required(ErrorMessage = "Authenticator code is required.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Authenticator code must be 6 digits.")]
    public string Code { get; set; } = string.Empty;
}

public class AuthenticatorSetupDto
{
    public string SharedKey { get; set; } = string.Empty;
    public string AuthenticatorUri { get; set; } = string.Empty;
}

public class ChnagePasswordDto
{
     [Required(ErrorMessage = "Password is required.")]
    public string CurrentPassword { get; set; }=string.Empty;

    
    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters.")]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).+$",ErrorMessage = "Password must contain uppercase, lowercase, number and special character.")]
    public string NewPassword { get; set; }=string.Empty;
}


public class ProfileResponseDto
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public string? GitHubUserName { get; set; }
    public string? GitHubAvatarUrl { get; set; }
    public string? ProfileImage { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AttendanceStatus { get; set; }

    public bool TotpEnabled { get; set; }
}

public class ActiveAndDeActiveUserDto
{
    public Guid UserId { get; set; }
    public int Active { get; set; }
}

public class EditProfileDto
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(100, ErrorMessage = "Full name cannot exceed 100 characters.")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Phone number is required.")]
    [RegularExpression(@"^[0-9]{10}$",
        ErrorMessage = "Please enter a valid 10-digit phone number.")]
    public string PhoneNumber { get; set; } = string.Empty;
}

public class AssignDevloperDto
{
    [Required]
    public Guid DevloperID { get; set; }

    [Required]
    public Guid ManagerID { get; set; }
}

public class ManagerDeveloperDto
{
    public Guid ManagerId { get; set; }
    public string ManagerName { get; set; } = string.Empty;
    public string ManagerEmail { get; set; } = string.Empty;

    public List<DeveloperDto> Developers { get; set; } = new();
}

public class DeveloperDto
{
    public Guid DeveloperId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class UpdateProfileImageDto
{
    [Required]
    public IFormFile Image { get; set; } = default!;
}

