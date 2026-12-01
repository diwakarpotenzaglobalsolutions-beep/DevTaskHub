using System;
using System.Security.Claims;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Models;
using Microsoft.AspNetCore.Identity;
using OtpNet;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Services;

public interface IAuthServices
{
    Task<RegisterResponseDto> RegisterUserAsync(Guid currentUserId, RegisterRequestDto authDto,
        CancellationToken cancellationToken = default);
    Task<LoginResponseDto?> RefreshTokenAsync(RefreshTokenDto request, CancellationToken cancellationToken = default);
    Task<LoginResponseDto> LoginAsync(LoginDto loginDto, CancellationToken cancellationToken = default);
    Task<LoginResponseDto> VerifyLoginAuthenticatorAsync(VerifyLoginAuthenticatorDto request, CancellationToken cancellationToken);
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
    Task<string> UpdateProfileImageAsync(Guid userId, IFormFile image, CancellationToken cancellationToken=default);
    Task<(Stream Stream, string ContentType)> GetProfileImageAsync(Guid userId, Guid? companyId, string fileName,
        CancellationToken cancellationToken);

}

public class AuthServices : IAuthServices
{
    private readonly MySqlDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public AuthServices(MySqlDbContext context, IConfiguration configuration,IWebHostEnvironment webHostEnvironment)
    {
        _context = context;
        _configuration = configuration;
        _environment=webHostEnvironment;
    }
    private string CreateToken(User user, string roleName, long companyVersion) =>
        SaasCredentials.Sign(_configuration, _configuration["AppSettings:Audience"],
        [
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.NameIdentifier, user.UserID.ToString()),
            new Claim(ClaimTypes.Role, roleName),
            new Claim(CurrentTenant.CompanyIdClaim, user.CompanyId.ToString()),
            new Claim(SaasCredentials.TokenTypeClaim, SaasCredentials.CompanyUser),
            new Claim(SaasCredentials.CompanyVersionClaim, companyVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))
        ], DateTime.UtcNow.AddHours(1));

    private static async Task<string> GenerateAndSaveRefreshToken(
        MySqlDbContext context, User user, long companyVersion, CancellationToken cancellationToken)
    {
        var refreshToken = SaasCredentials.NewToken();
        user.RefreshToken = SaasCredentials.Hash(refreshToken);
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(1);
        user.RefreshCompanyVersion = companyVersion;
        await context.SaveChangesAsync(cancellationToken);
        return refreshToken;
    }

    public async Task<LoginResponseDto?> RefreshTokenAsync(RefreshTokenDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return null;

        var hash = SaasCredentials.Hash(request.RefreshToken);
        var now = DateTime.UtcNow;
        var account = await (from employee in CredentialUsers()
                             join company in _context.Companies.AsNoTracking() on employee.CompanyId equals company.CompanyId
                             where employee.RefreshToken == hash && employee.IsActive && employee.RefreshTokenExpiry > now &&
                                 company.IsActive && company.EmailVerifiedAt != null && employee.RefreshCompanyVersion == company.AuthVersion
                             select new { employee.UserID, employee.CompanyId, company.AuthVersion, company.PrimaryColor, company.SecondaryColor, company.LogoContentType }).SingleOrDefaultAsync(cancellationToken);
        if (account is null)
            return null;

        await using var tenantContext = _context.ForCredentialLifecycle(account.CompanyId);
        var user = await tenantContext.Users.SingleOrDefaultAsync(u => u.UserID == account.UserID && u.IsActive &&
            u.RefreshToken == hash && u.RefreshTokenExpiry > now && u.RefreshCompanyVersion == account.AuthVersion, cancellationToken);
        if (user is null)
            return null;

        try
        {
            var role = await GetRoleNameAsync(tenantContext, user.RoleId, cancellationToken);
            var refreshToken = await GenerateAndSaveRefreshToken(tenantContext, user, account.AuthVersion, cancellationToken);
            var subscription = await CompanyAccess.SubscriptionAsync(_context, account.CompanyId, cancellationToken);
            return new LoginResponseDto
            {
                UserId = user.UserID,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Role = role,
                PrimaryColor = account.PrimaryColor,
                SecondaryColor = account.SecondaryColor,
                LogoUrl = CompanyAccess.Logo(account.LogoContentType),
                HasSubscription = subscription.HasSubscription,
                OnTrial = subscription.OnTrial,
                TrialEndsOn = subscription.TrialEndsOn,
                SubscriptionMessage = subscription.Message,
                SubscriptionPlan = subscription.PlanName,
                SubscriptionEndsOn = subscription.EndsOn,
                Token = CreateToken(user, role, account.AuthVersion),
                RefreshToken = refreshToken
            };
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
    }

    public async Task<RegisterResponseDto> RegisterUserAsync(Guid currentUserId, RegisterRequestDto authDto,
        CancellationToken cancellationToken = default)
    {
        if (!await _context.Users.AsNoTracking().AnyAsync(user => user.UserID == currentUserId && user.IsActive &&
            (user.RoleId == UserRoles.AdminId || user.RoleId == UserRoles.HrId), cancellationToken))
            throw new AppException(StatusCodes.Status403Forbidden, "Only Admin or HR can register employees.");

        var email = authDto.Email.Trim().ToLowerInvariant();

        var roleId = UserRole.Developer.ToId();

        var role = await _context.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.RoleId == roleId, cancellationToken);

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
        _context.Users.Add(user);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySql.Data.MySqlClient.MySqlException
            { Number: 1062 } duplicate && duplicate.Message.Contains("UX_Users_Email", StringComparison.Ordinal))
        {
            throw new AppException(StatusCodes.Status409Conflict, "Email already registered.");
        }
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


    public async Task<LoginResponseDto> LoginAsync(LoginDto loginDto, CancellationToken cancellationToken)
    {
        var email = SaasCredentials.Email(loginDto.Email);
        var company = await FindActiveCompanyAsync(loginDto.CompanyCode, cancellationToken);
        var account = company is null ? null : await CredentialUsers()
            .SingleOrDefaultAsync(user => user.CompanyId == company.Id && user.Email == email, cancellationToken);
        if (!SaasCredentials.MatchesPassword(account, account?.PasswordHash, loginDto.Password) ||
            account is not { IsActive: true } || company is null)
            throw InvalidCredentials();

        if (account.TotpEnabled && string.IsNullOrWhiteSpace(loginDto.AuthenticatorCode))
        {
            await using var context = _context.ForCredentialLifecycle(company.Id);
            var user = await ReloadCredentialUserAsync(context, account, cancellationToken);
            var token = SaasCredentials.NewToken();
            user.LoginChallengeHash = SaasCredentials.ChallengeHash(company.Version, token);
            user.LoginChallengeExpiresAt = DateTime.UtcNow.AddMinutes(3);
            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw InvalidCredentials();
            }
            return new LoginResponseDto { ChallengeToken = token };
        }

        return await CompleteLoginAsync(account, company, loginDto.AuthenticatorCode, cancellationToken);
    }

    public async Task<LoginResponseDto> VerifyLoginAuthenticatorAsync(
        VerifyLoginAuthenticatorDto request, CancellationToken cancellationToken)
    {
        var company = await FindActiveCompanyAsync(request.CompanyCode, cancellationToken) ?? throw InvalidCredentials();
        var hash = SaasCredentials.ChallengeHash(company.Version, request.ChallengeToken);
        var now = DateTime.UtcNow;
        var account = await CredentialUsers().SingleOrDefaultAsync(user => user.CompanyId == company.Id &&
            user.IsActive && user.TotpEnabled && user.LoginChallengeHash == hash &&
            user.LoginChallengeExpiresAt > now, cancellationToken) ?? throw InvalidCredentials();
        return await CompleteLoginAsync(account, company, request.AuthenticatorCode, cancellationToken);
    }

    private async Task<LoginResponseDto> CompleteLoginAsync(
        User account, LoginCompany company, string? authenticatorCode, CancellationToken cancellationToken)
    {
        await using var context = _context.ForCredentialLifecycle(company.Id);
        var user = await ReloadCredentialUserAsync(context, account, cancellationToken);
        if (user.TotpEnabled)
        {
            if (!SaasCredentials.TryTotp(user.TotpSecret, authenticatorCode, user.LastTotpStep, out var step))
                throw InvalidCredentials();
            user.LastTotpStep = step;
        }

        ClearLoginChallenge(user);
        try
        {
            return await BuildLoginResponseAsync(context, user, company, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw InvalidCredentials();
        }
    }

    private static async Task<User> ReloadCredentialUserAsync(MySqlDbContext context, User account, CancellationToken cancellationToken) =>
        await context.Users.SingleOrDefaultAsync(user => user.UserID == account.UserID &&
            user.IsActive && user.RowVersion == account.RowVersion, cancellationToken) ?? throw InvalidCredentials();

    private IQueryable<User> CredentialUsers() => _context.Users.AsNoTracking()
        .IgnoreQueryFilters([MySqlDbContext.TenantFilter]);

    private Task<LoginCompany?> FindActiveCompanyAsync(string companyCode, CancellationToken cancellationToken)
    {
        var code = SaasCredentials.CompanyCode(companyCode);
        return _context.Companies.AsNoTracking()
            .Where(company => company.CompanyCode == code && company.IsActive && company.EmailVerifiedAt != null)
            .Select(company => new LoginCompany(company.CompanyId, company.AuthVersion, company.PrimaryColor, company.SecondaryColor, company.LogoContentType))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private sealed record LoginCompany(Guid Id, long Version, string PrimaryColor, string SecondaryColor, string? LogoContentType);

    private static AppException InvalidCredentials() =>
        new(StatusCodes.Status401Unauthorized, "Invalid credentials or authenticator code.");

    private static async Task<string> GetRoleNameAsync(MySqlDbContext context, Guid roleId, CancellationToken cancellationToken) =>
        await context.Roles.AsNoTracking().Where(role => role.RoleId == roleId).Select(role => role.RoleName)
            .SingleOrDefaultAsync(cancellationToken) ?? throw InvalidCredentials();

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
        var authenticatorUri = $"otpauth://totp/{label}?secret={sharedKey}&issuer={Uri.EscapeDataString(issuer)}&digits=6";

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

        if (!SaasCredentials.TryTotp(user.TotpSecret, request.Code, null, out var step))
        {
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid authenticator code.");
        }

        user.TotpEnabled = true;
        user.LastTotpStep = step;
        RevokePendingCredentials(user);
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
        user.LastTotpStep = null;
        RevokePendingCredentials(user);
        user.UpdatedAt = DateTime.UtcNow;
    }

    private static void ClearLoginChallenge(User user)
    {
        user.LoginChallengeHash = null;
        user.LoginChallengeExpiresAt = null;
    }

    private static void RevokePendingCredentials(User user)
    {
        ClearLoginChallenge(user);
        user.RefreshToken = string.Empty;
        user.RefreshTokenExpiry = DateTime.UtcNow;
    }

    private async Task<LoginResponseDto> BuildLoginResponseAsync(
        MySqlDbContext tenantContext, User user, LoginCompany company, CancellationToken cancellationToken)
    {
        var role = await GetRoleNameAsync(tenantContext, user.RoleId, cancellationToken);
        string? managerName = "";

        if (user.RoleId == UserRole.Hr.ToId())
        {
            var admin = await tenantContext.Users
                .Where(u => u.RoleId == UserRole.Admin.ToId() && u.IsActive && !u.IsDeleted)
                .OrderBy(u => u.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (admin != null && user.ManagerId != admin.UserID)
            {
                user.ManagerId = admin.UserID;
                user.UpdatedAt = DateTime.UtcNow;
            }

            managerName = admin?.FullName ?? "";
        }
        else if (user.RoleId != UserRole.Admin.ToId())
        {
            Guid? managerId = user.ManagerId;
            if (managerId.HasValue)
            {
                managerName = await tenantContext.Users.Where(u => u.UserID == managerId.Value && u.IsActive && !u.IsDeleted).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken);
            }
            else
            {
                managerName = await tenantContext.Users.Where(u => u.RoleId == UserRole.Admin.ToId() && u.IsActive && !u.IsDeleted).OrderBy(u => u.CreatedAt).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken);
            }
        }

        var refreshToken = await GenerateAndSaveRefreshToken(tenantContext, user, company.Version, cancellationToken);
        var subscription = await CompanyAccess.SubscriptionAsync(_context, company.Id, cancellationToken);
        return new LoginResponseDto
        {
            UserId = user.UserID,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Role = role,
            ManagerName = managerName,
            PrimaryColor = company.PrimaryColor,
            SecondaryColor = company.SecondaryColor,
            LogoUrl = CompanyAccess.Logo(company.LogoContentType),
            HasSubscription = subscription.HasSubscription,
            OnTrial = subscription.OnTrial,
            TrialEndsOn = subscription.TrialEndsOn,
            SubscriptionMessage = subscription.Message,
            SubscriptionPlan = subscription.PlanName,
            SubscriptionEndsOn = subscription.EndsOn,
            Token = CreateToken(user, role, company.Version),
            RefreshToken = refreshToken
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
        RevokePendingCredentials(user);
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<ProfileResponseDto> GetProfileDetails(Guid userId)
    {
        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserID == userId);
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
            ProfileImage = user.ProfileImage,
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
            RevokePendingCredentials(user);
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
            ProfileImage = user.ProfileImage,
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


    public async Task<string> UpdateProfileImageAsync(Guid userId, IFormFile image, CancellationToken cancellationToken)
    {
        const long maxFileSize = 2 * 1024 * 1024;
        if (image is null || image.Length == 0)
            throw new AppException(StatusCodes.Status400BadRequest, "Please select a profile image.");
        if (image.Length > maxFileSize)
            throw new AppException(StatusCodes.Status400BadRequest, "Profile image cannot exceed 2 MB.");

        var user = await _context.Users.FirstOrDefaultAsync(row => row.UserID == userId && row.IsActive, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "User not found or inactive.");

        await using var source = image.OpenReadStream();
        var header = new byte[12];
        if (await source.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken) != header.Length)
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid image file.");

        var extension = header switch
        {
            [0xFF, 0xD8, 0xFF, ..] => ".jpg",
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => ".png",
            _ when header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8) => ".webp",
            _ => throw new AppException(StatusCodes.Status400BadRequest, "Only JPG, PNG and WebP images are allowed.")
        };

        var directory = ProfileImageDirectory(user.CompanyId);
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.CreateVersion7():D}{extension}";
        var filePath = Path.Combine(directory, fileName);
        var createdFile = false;
        try
        {
            await using var destination = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 81920, useAsync: true);
            createdFile = true;
            await destination.WriteAsync(header, cancellationToken);
            await source.CopyToAsync(destination, cancellationToken);
        }
        catch
        {
            if (createdFile)
                TryDeleteProfileImage(filePath);
            throw;
        }

        var prefix = ProfileImagePrefix(user.CompanyId);
        var previous = user.ProfileImage;
        user.ProfileImage = prefix + fileName;
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            TryDeleteProfileImage(filePath);
            throw;
        }

        // Legacy files were in a shared directory. Keep them available only through the protected legacy route.
        if (previous?.StartsWith(prefix, StringComparison.Ordinal) == true &&
            ProfileImageContentType(previous[prefix.Length..]) is not null)
            TryDeleteProfileImage(Path.Combine(directory, previous[prefix.Length..]));

        return user.ProfileImage;
    }

    public async Task<(Stream Stream, string ContentType)> GetProfileImageAsync(Guid userId, Guid? companyId,
        string fileName, CancellationToken cancellationToken)
    {
        var contentType = ProfileImageContentType(fileName);
        if (contentType is null)
            throw ProfileImageNotFound();

        var expected = ProfileImagePrefix(companyId) + fileName;
        var ownsPhoto = await _context.Users.AsNoTracking().AnyAsync(user => user.UserID == userId &&
            user.IsActive && (companyId == null || user.CompanyId == companyId) &&
            user.ProfileImage == expected, cancellationToken);
        if (!ownsPhoto)
            throw ProfileImageNotFound();

        try
        {
            var stream = new FileStream(Path.Combine(ProfileImageDirectory(companyId), fileName),
                FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 81920, useAsync: true);
            return (stream, contentType);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw ProfileImageNotFound();
        }
    }

    private string ProfileImageDirectory(Guid? companyId)
    {
        if (companyId is null)
            return Path.Combine(_environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot"), "profile-images");

        var root = _configuration["ProfileImages:StoragePath"] ?? Path.Combine(_environment.ContentRootPath, "App_Data", "profile-images");
        return Path.Combine(root, companyId.Value.ToString("D"));
    }

    private static string ProfileImagePrefix(Guid? companyId) => companyId is Guid id
        ? $"/profile-images/{id:D}/"
        : "/profile-images/";

    private static string? ProfileImageContentType(string fileName)
    {
        if (fileName.Length is < 40 or > 41 || fileName[36] != '.' ||
            !Guid.TryParseExact(fileName.AsSpan(0, 36), "D", out _))
            return null;

        return fileName[36..] switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };
    }

    private static AppException ProfileImageNotFound() =>
        new(StatusCodes.Status404NotFound, "Profile image not found.");

    private static void TryDeleteProfileImage(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // A cleanup failure must not invalidate the saved photo.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
