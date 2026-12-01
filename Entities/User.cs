using System.ComponentModel.DataAnnotations;

namespace DevTaskHubBackend.Entities;

public class User : BaseEntity, ICompanyScoped
{
    public Guid CompanyId { get; set; }

    [Key]
    public Guid UserID { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public Guid RoleId { get; set; }  

    public Guid? ManagerId { get; set; }
    public long? GitHubId { get; set; }
    public string? GitHubUserName { get; set; }

    public string? GitHubProfileUrl { get; set; }
    public string? GitHubAvatarUrl { get; set; }
    public string? TotpSecret { get; set; }
    public bool TotpEnabled { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsDeleted { get; set; }

    public uint RowVersion { get; set; }
      public string RefreshToken { get; set; }=string.Empty;

  public DateTime RefreshTokenExpiry {get;set;} = DateTime.UtcNow;
    public long RefreshCompanyVersion { get; set; }
    public string? LoginChallengeHash { get; set; }
    public DateTime? LoginChallengeExpiresAt { get; set; }
    public long? LastTotpStep { get; set; }


  public string? ProfileImage { get; set; }
}
