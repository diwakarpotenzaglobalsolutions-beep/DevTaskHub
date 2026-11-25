using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using Microsoft.AspNetCore.Identity;
using OtpNet;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace DevTaskHubBackend.Services;

public interface IAuthServices
{
    Task<RegisterResponseDto> RegisterUserAsync(RegisterRequestDto authDto);
    Task<LoginResponseDto?> RefreshTokenAsync(RefreshTokenDto request, CancellationToken cancellationToken = default);
    Task<LoginResponseDto> LoginAsync(LoginDto loginDto, CancellationToken cancellationToken = default);
    Task<AuthenticatorSetupDto> SetupAuthenticatorAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> EnableAuthenticatorAsync(Guid userId, EnableAuthenticatorDto request, CancellationToken cancellationToken = default);
    Task<bool> ResetAuthenticatorForUserAsync(Guid targetUserId, CancellationToken cancellationToken = default);
    Task<bool> ChnagePassword(Guid userId, ChnagePasswordDto chnagePasswordDto);
    Task<ProfileResponseDto> GetProfileDetails(Guid userId);
    Task<bool> ActiveAndDeActiveUserAsync(ActiveAndDeActiveUserDto activeAndDeActiveUserDto, CancellationToken cancellationToken = default);
    Task<ProfileResponseDto> EditProfileAsync(Guid userId, EditProfileDto request, CancellationToken cancellationToken = default);
    Task<bool> AssignDevloperToManagerAsync(AssignDevloperDto assignDevloperDto, CancellationToken cancellationToken = default);
    Task<List<ProfileResponseDto>> GetMyDevelopersAsync(Guid managerId, CancellationToken cancellationToken = default);
    Task<List<ManagerDeveloperDto>> GetManagerDevelopersAsync(CancellationToken cancellationToken = default);

}

public class AuthServices : IAuthServices
{
    private readonly MySqlDbContext _context;
    private readonly IConfiguration _configuration;


    public AuthServices(MySqlDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }
    private string CreateToken(User user)
    {
        var claims = new List<Claim>
        {
          new Claim(ClaimTypes.Name,user.FullName),
          new Claim(ClaimTypes.NameIdentifier,user.UserID.ToString()),
          new Claim(ClaimTypes.Role,RoleHelper.GetRoleName(user.RoleId))
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_configuration.GetValue<string>("AppSettings:Token")!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha512);
        var tokenDescriptor = new JwtSecurityToken(
            issuer: _configuration.GetValue<string>("AppSettings:Issuer"),
            audience: _configuration.GetValue<string>("AppSettings:Audience"),
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: creds
        );
        return new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
    }




    private async Task<string> GenrateAndSaveRefreshToken(User user, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var randomNumber = new byte[32];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(randomNumber);
        var refreshToken = Convert.ToBase64String(randomNumber);
        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(1);
        await _context.SaveChangesAsync(cancellationToken);
        return refreshToken;

    }




    public async Task<LoginResponseDto?> RefreshTokenAsync(RefreshTokenDto request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return null;

        User? user = await _context.Users.FirstOrDefaultAsync(u => u.RefreshToken == request.RefreshToken, cancellationToken);
        if (user is null || user.RefreshTokenExpiry <= DateTime.UtcNow)
            return null;

        return new LoginResponseDto
        {
            UserId = user.UserID,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Token = CreateToken(user),
            RefreshToken = await GenrateAndSaveRefreshToken(user, cancellationToken)
        };
    }


    public async Task<RegisterResponseDto> RegisterUserAsync(RegisterRequestDto authDto)
    {
        var email = authDto.Email.Trim().ToLowerInvariant();

        var exists = await _context.Users.AnyAsync(u => u.Email == email);

        if (exists)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Email already registered.");
        }

        var roleId = UserRole.Developer.ToId();

        var role = await _context.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.RoleId == roleId);

        if (role == null)
        {
            throw new AppException(StatusCodes.Status500InternalServerError, "Developer role not found in database.");
        }
        var user = new User
        {
            RoleId = role.RoleId,
            FullName = authDto.FullName.Trim(),
            Email = email,
            PhoneNumber = authDto.PhoneNumber,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            IsDeleted = false
        };

        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, authDto.Password);
        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();
        return new RegisterResponseDto
        {
            UserId = user.UserID,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = role.RoleName,
            CreatedAt = user.CreatedAt
        };
    }


    public async Task<LoginResponseDto> LoginAsync(LoginDto loginDto,CancellationToken cancellationToken)
    {
        var email = loginDto.Email.Trim().ToLowerInvariant();
        var user = await _context.Users.FirstOrDefaultAsync(
            u => u.Email == email && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            throw new AppException(StatusCodes.Status404NotFound,"Invalid email");
        }

        if (new PasswordHasher<User>().VerifyHashedPassword(
            user,
            user.PasswordHash,
            loginDto.Password) == PasswordVerificationResult.Failed)
        {
            throw new AppException(StatusCodes.Status404NotFound,"Invalid password.");
        }
        if (!user.IsActive)
        {
            throw new AppException(StatusCodes.Status403Forbidden,"Your account is suspended. Please contact your administrator.");
        }

        if (user.TotpEnabled)
        {
            if (string.IsNullOrWhiteSpace(loginDto.AuthenticatorCode))
            {
                throw new AppException(StatusCodes.Status400BadRequest, "Authenticator code is required.");
            }

            if (!VerifyAuthenticatorCode(user.TotpSecret, loginDto.AuthenticatorCode))
            {
                throw new AppException(StatusCodes.Status401Unauthorized, "Invalid authenticator code.");
            }
        }

        return await BuildLoginResponseAsync(user, cancellationToken);
    }

    public async Task<AuthenticatorSetupDto> SetupAuthenticatorAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId && !u.IsDeleted, cancellationToken);
        if (user is null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "User not found.");
        }

        if (user.TotpEnabled)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Authenticator is already enabled.");
        }

        var secretBytes = KeyGeneration.GenerateRandomKey(20);
        var sharedKey = Base32Encoding.ToString(secretBytes);
        user.TotpSecret = sharedKey;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        var issuer = "DevTaskHub";
        var label = Uri.EscapeDataString($"{issuer}:{user.Email}");
        var authenticatorUri =$"otpauth://totp/{label}?secret={sharedKey}&issuer={Uri.EscapeDataString(issuer)}&digits=6";

        return new AuthenticatorSetupDto
        {
            SharedKey = sharedKey,
            AuthenticatorUri = authenticatorUri
        };
    }

    public async Task<bool> EnableAuthenticatorAsync(Guid userId, EnableAuthenticatorDto request, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId && !u.IsDeleted, cancellationToken);
        if (user is null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "User not found.");
        }

        if (user.TotpEnabled)
        {
            throw new AppException(StatusCodes.Status409Conflict, "Authenticator is already enabled.");
        }

        if (string.IsNullOrWhiteSpace(user.TotpSecret))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Run Setup-Authenticator first.");
        }

        if (!VerifyAuthenticatorCode(user.TotpSecret, request.Code))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid authenticator code.");
        }

        user.TotpEnabled = true;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> ResetAuthenticatorForUserAsync(Guid targetUserId, CancellationToken cancellationToken)
    {
        if (targetUserId == Guid.Empty)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "A valid user id is required.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == targetUserId && !u.IsDeleted, cancellationToken);
        if (user is null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "User not found.");
        }

        if (!user.TotpEnabled && string.IsNullOrWhiteSpace(user.TotpSecret))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Authenticator is not set up for this user.");
        }

        ClearAuthenticator(user);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static void ClearAuthenticator(User user)
    {
        user.TotpEnabled = false;
        user.TotpSecret = null;
        user.UpdatedAt = DateTime.UtcNow;
    }

    private static bool VerifyAuthenticatorCode(string? base32Secret, string code)
    {
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var secretBytes = Base32Encoding.ToBytes(base32Secret.Replace(" ", string.Empty, StringComparison.Ordinal));
        var totp = new Totp(secretBytes);
        return totp.VerifyTotp(code.Trim(), out _, new VerificationWindow(previous: 1, future: 1));
    }

    private async Task<LoginResponseDto> BuildLoginResponseAsync(User user, CancellationToken cancellationToken)
    {
        string? managerName = "";

        if (user.RoleId == UserRole.Hr.ToId())
        {
            var admin = await _context.Users
                .Where(u => u.RoleId == UserRole.Admin.ToId() && u.IsActive && !u.IsDeleted)
                .OrderBy(u => u.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (admin != null && user.ManagerId != admin.UserID)
            {
                user.ManagerId = admin.UserID;
                user.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
            }

            managerName = admin?.FullName ?? "";
        }
        else if (user.RoleId != UserRole.Admin.ToId())
        {
            Guid? managerId = user.ManagerId;
            if (managerId.HasValue)
            {
                managerName = await _context.Users.Where(u => u.UserID == managerId.Value && u.IsActive && !u.IsDeleted).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken);
            }
            else
            {
                managerName = await _context.Users.Where(u => u.RoleId == UserRole.Admin.ToId() && u.IsActive && !u.IsDeleted).OrderBy(u => u.CreatedAt).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken);
            }
        }

        return new LoginResponseDto
        {
            UserId = user.UserID,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = RoleHelper.GetRoleName(user.RoleId),
            ManagerName = managerName,
            Token = CreateToken(user),
            RefreshToken = await GenrateAndSaveRefreshToken(user, cancellationToken)
        };
    }

    public async Task<bool> ChnagePassword(Guid userId, ChnagePasswordDto chnagePasswordDto)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
        if (user == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "No account found.");
        }

        var hasher = new PasswordHasher<User>();
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, chnagePasswordDto.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Current password is wrong.");
        }

        user.PasswordHash = hasher.HashPassword(user, chnagePasswordDto.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<ProfileResponseDto> GetProfileDetails(Guid userId)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId);
        if (user == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "No account found.");
        }

        return new ProfileResponseDto
        {
            UserId = user.UserID,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = RoleHelper.GetRoleName(user.RoleId),
            IsActive = user.IsActive,
            GitHubUserName = user.GitHubUserName,
            GitHubAvatarUrl = user.GitHubAvatarUrl,
            TotpEnabled = user.TotpEnabled
        };
    }


    public async Task<bool> ActiveAndDeActiveUserAsync(ActiveAndDeActiveUserDto activeAndDeActiveUserDto, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == activeAndDeActiveUserDto.UserId && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "User not found");
        }
        if (activeAndDeActiveUserDto.Active == 1)
        {
            user.IsActive = true;
            user.UpdatedAt = DateTime.UtcNow;
        }
        if (activeAndDeActiveUserDto.Active == 0)
        {
            user.IsActive = false;
            user.UpdatedAt = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync(cancellationToken);

        return true;

    }

    public async Task<ProfileResponseDto> EditProfileAsync(Guid userId, EditProfileDto request, CancellationToken cancellationToken)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.UserID == userId && !u.IsDeleted, cancellationToken);

        if (user == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "User not found.");
        }
        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber.Trim();

        user.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new ProfileResponseDto
        {
            UserId = user.UserID,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = RoleHelper.GetRoleName(user.RoleId),
            IsActive = user.IsActive,
            GitHubUserName = user.GitHubUserName,
            GitHubAvatarUrl = user.GitHubAvatarUrl,
            TotpEnabled = user.TotpEnabled
        };
    }



    public async Task<bool> AssignDevloperToManagerAsync(AssignDevloperDto assignDevloperDto, CancellationToken cancellationToken)
    {
        var devloper = await _context.Users.FirstOrDefaultAsync(u => u.UserID == assignDevloperDto.DevloperID && !u.IsDeleted, cancellationToken);
        if (devloper == null)
        {
            throw new AppException(StatusCodes.Status404NotFound, "Developer not found.");
        }
        if (devloper.RoleId != UserRole.Developer.ToId())
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Selected user is not a developer.");
        }
        var manager = await _context.Users.FirstOrDefaultAsync(u => u.UserID == assignDevloperDto.ManagerID && !u.IsDeleted, cancellationToken);
        if (manager == null)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Project Manager not found.");
        }
        if (manager.RoleId != UserRole.Manager.ToId())
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Selected user is not a Project Manager.");
        }
        if (!devloper.IsActive || !manager.IsActive)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Developer and Project Manager must be active.");
        }
        if (devloper.ManagerId == manager.UserID)
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Developer is already assigned to this Project Manager.");
        }
        devloper.ManagerId = manager.UserID;
        devloper.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<ProfileResponseDto>> GetMyDevelopersAsync(Guid managerId, CancellationToken cancellationToken)
    {
        var devloper = await _context.Users.AsNoTracking().Where(u => u.ManagerId == managerId && u.RoleId == UserRole.Developer.ToId() && u.IsActive && !u.IsDeleted)
        .Select(u => new ProfileResponseDto
        {
            UserId = u.UserID,
            FullName = u.FullName,
            Email = u.Email,
            PhoneNumber = u.PhoneNumber ?? string.Empty,
            Role = "Developer",
            IsActive = u.IsActive
        }
        ).ToListAsync(cancellationToken);

        return devloper;
    }

    public async Task<List<ManagerDeveloperDto>> GetManagerDevelopersAsync(CancellationToken cancellationToken)
    {
        var managers = await _context.Users.AsNoTracking().Where(u => u.RoleId == UserRole.Manager.ToId() && !u.IsDeleted).Select(u => new
        {
            u.UserID,
            u.FullName,
            u.Email
        }).ToListAsync(cancellationToken);

        var developers = await _context.Users.AsNoTracking().Where(u => u.RoleId == UserRole.Developer.ToId() && !u.IsDeleted && u.ManagerId != null)
            .Select(u => new
            {
                u.UserID,
                u.FullName,
                u.Email,
                u.IsActive,
                u.ManagerId
            })
            .ToListAsync(cancellationToken);

        return managers.Select(manager => new ManagerDeveloperDto
        {
            ManagerId = manager.UserID,
            ManagerName = manager.FullName,
            ManagerEmail = manager.Email,

            Developers = developers.Where(d => d.ManagerId == manager.UserID).Select(d => new DeveloperDto
            {
                DeveloperId = d.UserID,
                FullName = d.FullName,
                Email = d.Email,
                IsActive = d.IsActive
            }).ToList()

        }).ToList();
    }

}