using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace DevTaskHubBackend.Services;

public interface ICompanyServices
{
    Task<CompanyRegistrationResponseDto> RegisterAsync(CompanyRegistrationDto request, CancellationToken cancellationToken);
    Task VerifyEmailAsync(VerifyCompanyEmailDto request, CancellationToken cancellationToken);
    Task<string?> ResendVerificationAsync(ResendCompanyVerificationDto request, CancellationToken cancellationToken);
    Task<CompanyResponseDto> GetMyCompanyAsync(CancellationToken cancellationToken);
    Task<CompanyResponseDto> UpdateMyCompanyAsync(Guid userId, UpdateMyCompanyDto request, CancellationToken cancellationToken);
    Task<string?> UpdateLogoAsync(Guid userId, IFormFile? logo, CancellationToken cancellationToken);
    Task RemoveLogoAsync(Guid userId, CancellationToken cancellationToken);
    Task<(byte[] Content, string ContentType)> GetLogoAsync(CancellationToken cancellationToken);
    Task<CompanySubscriptionViewDto> GetMySubscriptionAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SubscriptionPlanDto>> GetPublicPlansAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PlatformCompanyDto>> GetCompaniesAsync(CompanySearchDto request, CancellationToken cancellationToken);
    Task UpdateStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken);
    Task UpdateForPlatformAsync(Guid id, UpdatePlatformCompanyDto request, CancellationToken cancellationToken);
    Task<PlatformCreatedCompanyDto> CreateForPlatformAsync(PlatformCreateCompanyDto request, CancellationToken cancellationToken);
}

public sealed class CompanyServices(MySqlDbContext db, ICurrentTenant tenant, ICompanyVerificationSender mail,
    ILogger<CompanyServices> logger) : ICompanyServices
{
    public async Task<CompanyRegistrationResponseDto> RegisterAsync(CompanyRegistrationDto request, CancellationToken cancellationToken)
    {
        mail.EnsureConfigured();
        var now = DateTime.UtcNow;
        var token = SaasCredentials.NewToken();
        var company = new Companies
        {
            CompanyName = request.CompanyName.Trim(),
            Email = SaasCredentials.Email(request.CompanyEmail),
            PhoneNumber = request.PhoneNumber.Trim(),
            CreatedAt = now,
            VerificationTokenHash = SaasCredentials.Hash(token),
            VerificationSentAt = now,
            VerificationExpiresAt = now.AddDays(1)
        };
        AssignColors(company);
        var user = new User
        {
            UserID = Guid.CreateVersion7(),
            CompanyId = company.CompanyId,
            RoleId = UserRoles.AdminId,
            FullName = request.AdminFullName.Trim(),
            Email = SaasCredentials.Email(request.AdminEmail),
            CreatedAt = now
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, request.Password);

        await SaveNewCompanyAsync(company, user, cancellationToken);

        await SendVerificationAsync(company.Email, company.CompanyCode, token, cancellationToken);
        return new CompanyRegistrationResponseDto(company.CompanyId, company.CompanyCode,
            mail.ExposeTokenForLocalTesting ? token : null);
    }

    public async Task VerifyEmailAsync(VerifyCompanyEmailDto request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var code = SaasCredentials.CompanyCode(request.CompanyCode);
        var hash = SaasCredentials.Hash(request.Token);
        var changed = await db.Companies.Where(company => company.CompanyCode == code &&
                company.EmailVerifiedAt == null && company.VerificationTokenHash == hash && company.VerificationExpiresAt > now)
            .ExecuteUpdateAsync(update => update.SetProperty(company => company.EmailVerifiedAt, now)
                .SetProperty(company => company.UpdatedAt, now)
                .SetProperty(company => company.VerificationTokenHash, (string?)null)
                .SetProperty(company => company.VerificationExpiresAt, (DateTime?)null), cancellationToken);
        if (changed == 0)
            throw new AppException(StatusCodes.Status400BadRequest, "The verification token is invalid or expired.");
    }

    public async Task<string?> ResendVerificationAsync(ResendCompanyVerificationDto request, CancellationToken cancellationToken)
    {
        mail.EnsureConfigured();
        var now = DateTime.UtcNow;
        var code = SaasCredentials.CompanyCode(request.CompanyCode);
        var email = SaasCredentials.Email(request.CompanyEmail);
        var pending = await db.Companies.AsNoTracking()
            .Where(company => company.CompanyCode == code && company.Email == email && company.EmailVerifiedAt == null)
            .Select(company => new { company.CompanyId, company.Email }).SingleOrDefaultAsync(cancellationToken);
        if (pending is null)
            return null;

        var token = SaasCredentials.NewToken();
        var hash = SaasCredentials.Hash(token);
        var earliest = now.AddMinutes(-2);
        var changed = await db.Companies.Where(company => company.CompanyId == pending.CompanyId &&
                company.EmailVerifiedAt == null && (company.VerificationSentAt == null || company.VerificationSentAt <= earliest))
            .ExecuteUpdateAsync(update => update.SetProperty(company => company.VerificationTokenHash, hash)
                .SetProperty(company => company.VerificationSentAt, now)
                .SetProperty(company => company.VerificationExpiresAt, now.AddDays(1)), cancellationToken);
        if (changed != 1)
            return null;
        await SendVerificationAsync(pending.Email, code, token, cancellationToken);
        return mail.ExposeTokenForLocalTesting ? token : null;
    }

    public async Task<CompanyResponseDto> GetMyCompanyAsync(CancellationToken cancellationToken)
    {
        var companyId = tenant.CompanyId ?? throw new AppException(StatusCodes.Status403Forbidden, "A valid company is required.");
        return await db.Companies.AsNoTracking()
            .Where(company => company.CompanyId == companyId && company.IsActive && company.EmailVerifiedAt != null)
            .Select(company => new CompanyResponseDto(company.CompanyId, company.CompanyName, company.CompanyCode,
                company.Email, company.PhoneNumber, company.IsActive, company.PrimaryColor, company.SecondaryColor,
                company.LogoContentType == null ? null : CompanyAccess.LogoUrl)).SingleOrDefaultAsync(cancellationToken)
            ?? throw new AppException(StatusCodes.Status403Forbidden, "The company is unavailable.");
    }

    public async Task<CompanyResponseDto> UpdateMyCompanyAsync(Guid userId, UpdateMyCompanyDto request, CancellationToken cancellationToken)
    {
        var companyId = tenant.CompanyId ?? throw new AppException(StatusCodes.Status403Forbidden, "A valid company is required.");
        var isAdmin = await db.Users.AsNoTracking().AnyAsync(user => user.UserID == userId && user.CompanyId == companyId &&
            user.RoleId == UserRoles.AdminId && user.IsActive && !user.IsDeleted, cancellationToken);
        if (!isAdmin)
            throw new AppException(StatusCodes.Status403Forbidden, "Only a company administrator can update company details.");

        var company = await db.Companies.SingleOrDefaultAsync(row => row.CompanyId == companyId && row.IsActive &&
            row.EmailVerifiedAt != null, cancellationToken)
            ?? throw new AppException(StatusCodes.Status403Forbidden, "The company is unavailable.");
        company.CompanyName = request.CompanyName.Trim();
        company.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        if (!string.IsNullOrWhiteSpace(request.PrimaryColor))
            company.PrimaryColor = request.PrimaryColor.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(request.SecondaryColor))
            company.SecondaryColor = request.SecondaryColor.Trim().ToUpperInvariant();
        company.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return new CompanyResponseDto(company.CompanyId, company.CompanyName, company.CompanyCode,
            company.Email, company.PhoneNumber, company.IsActive, company.PrimaryColor, company.SecondaryColor,
            CompanyAccess.Logo(company.LogoContentType));
    }

    public async Task<string?> UpdateLogoAsync(Guid userId, IFormFile? logo, CancellationToken cancellationToken)
    {
        if (logo is null || logo.Length == 0)
            throw new AppException(StatusCodes.Status400BadRequest, "Select a logo image, or leave the company without one.");
        if (logo.Length > 2 * 1024 * 1024)
            throw new AppException(StatusCodes.Status400BadRequest, "Company logo cannot exceed 2 MB.");

        var company = await AdminCompanyAsync(userId, cancellationToken);
        await using var source = logo.OpenReadStream();
        var header = new byte[12];
        if (await source.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken) != header.Length)
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid image file.");
        var contentType = header switch
        {
            [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
            _ when header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8) => "image/webp",
            _ => throw new AppException(StatusCodes.Status400BadRequest, "Only JPG, PNG and WebP images are allowed.")
        };
        using var buffer = new MemoryStream();
        await buffer.WriteAsync(header, cancellationToken);
        await source.CopyToAsync(buffer, cancellationToken);
        company.LogoContent = buffer.ToArray();
        company.LogoContentType = contentType;
        company.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return CompanyAccess.LogoUrl;
    }

    public async Task RemoveLogoAsync(Guid userId, CancellationToken cancellationToken)
    {
        var company = await AdminCompanyAsync(userId, cancellationToken);
        company.LogoContent = null;
        company.LogoContentType = null;
        company.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<(byte[] Content, string ContentType)> GetLogoAsync(CancellationToken cancellationToken)
    {
        var companyId = tenant.CompanyId ?? throw new AppException(StatusCodes.Status403Forbidden, "A valid company is required.");
        var logo = await db.Companies.AsNoTracking()
            .Where(company => company.CompanyId == companyId && company.LogoContent != null && company.LogoContentType != null)
            .Select(company => new { company.LogoContent, company.LogoContentType })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "The company does not have a logo.");
        return (logo.LogoContent!, logo.LogoContentType!);
    }

    public async Task<CompanySubscriptionViewDto> GetMySubscriptionAsync(CancellationToken cancellationToken)
    {
        var companyId = tenant.CompanyId ?? throw new AppException(StatusCodes.Status403Forbidden, "A valid company is required.");
        var subscription = await CompanyAccess.SubscriptionAsync(db, companyId, cancellationToken);
        var supportPhone = await db.SystemSettings.AsNoTracking()
            .Where(setting => setting.SystemSettingId == SystemSetting.DefaultId)
            .Select(setting => setting.SupportPhone)
            .SingleOrDefaultAsync(cancellationToken);
        return new CompanySubscriptionViewDto(
            subscription.HasSubscription,
            subscription.Message,
            subscription.PlanName,
            subscription.StartsOn,
            subscription.EndsOn,
            supportPhone,
            subscription.OnTrial,
            subscription.TrialEndsOn);
    }

    public async Task<IReadOnlyList<SubscriptionPlanDto>> GetPublicPlansAsync(CancellationToken cancellationToken) =>
        await db.SubscriptionPlans.AsNoTracking()
            .Where(plan => plan.IsActive)
            .OrderBy(plan => plan.DurationMonths).ThenBy(plan => plan.PlanName)
            .Select(plan => new SubscriptionPlanDto(plan.SubscriptionPlanId, plan.PlanName, plan.DurationMonths,
                SubscriptionPlan.DurationLabel(plan.DurationMonths), plan.Amount, plan.EmployeeLimit, plan.IsActive))
            .ToListAsync(cancellationToken);

    private async Task<Companies> AdminCompanyAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = tenant.CompanyId ?? throw new AppException(StatusCodes.Status403Forbidden, "A valid company is required.");
        var isAdmin = await db.Users.AsNoTracking().AnyAsync(user => user.UserID == userId && user.CompanyId == companyId &&
            user.RoleId == UserRoles.AdminId && user.IsActive && !user.IsDeleted, cancellationToken);
        if (!isAdmin)
            throw new AppException(StatusCodes.Status403Forbidden, "Only a company administrator can update the logo.");
        return await db.Companies.SingleOrDefaultAsync(company => company.CompanyId == companyId && company.IsActive &&
                company.EmailVerifiedAt != null, cancellationToken)
            ?? throw new AppException(StatusCodes.Status403Forbidden, "The company is unavailable.");
    }

    public async Task<IReadOnlyList<PlatformCompanyDto>> GetCompaniesAsync(
        CompanySearchDto request, CancellationToken cancellationToken)
    {
        var companies = db.Companies.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            companies = companies.Where(company => company.CompanyCode.Contains(search) ||
                company.CompanyName.Contains(search) || company.Email.Contains(search));
        }
        if (request.IsActive is bool status)
            companies = companies.Where(company => company.IsActive == status);

        // The platform endpoint exposes only a per-company count of non-deleted employees.
        var employees = db.Users.AsNoTracking().IgnoreQueryFilters([MySqlDbContext.TenantFilter]);
        return await companies.OrderByDescending(company => company.CreatedAt).ThenBy(company => company.CompanyId)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(company => new PlatformCompanyDto(company.CompanyId, company.CompanyName,
                company.CompanyCode, company.Email, company.IsActive, company.CreatedAt,
                employees.Count(user => user.CompanyId == company.CompanyId),
                company.PhoneNumber, company.PrimaryColor, company.SecondaryColor)).ToListAsync(cancellationToken);
    }

    public async Task<PlatformCreatedCompanyDto> CreateForPlatformAsync(PlatformCreateCompanyDto request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var password = TemporaryPassword();
        var company = new Companies
        {
            CompanyName = request.CompanyName.Trim(),
            Email = SaasCredentials.Email(request.CompanyEmail),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            CreatedAt = now
        };
        ApplyChosenColors(company, request.PrimaryColor, request.SecondaryColor);
        var user = new User
        {
            UserID = Guid.CreateVersion7(),
            CompanyId = company.CompanyId,
            RoleId = UserRoles.AdminId,
            FullName = request.AdminFullName.Trim(),
            Email = SaasCredentials.Email(request.AdminEmail),
            CreatedAt = now
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);

        await SaveNewCompanyAsync(company, user, cancellationToken);

        var verified = await db.Companies.Where(row => row.CompanyId == company.CompanyId && row.EmailVerifiedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.EmailVerifiedAt, now)
                .SetProperty(row => row.UpdatedAt, now), cancellationToken);
        if (verified != 1)
            throw new AppException(StatusCodes.Status500InternalServerError, "The company was created but could not be activated.");

        return new PlatformCreatedCompanyDto(company.CompanyId, company.CompanyCode, user.Email, password);
    }

    private static void AssignColors(Companies company) =>
        ApplyChosenColors(company, null, null);

    private static void ApplyChosenColors(Companies company, string? primary, string? secondary)
    {
        var colors = SaasCredentials.CompanyColors(company.CompanyId);
        company.PrimaryColor = string.IsNullOrWhiteSpace(primary) ? colors.Primary : primary.Trim().ToUpperInvariant();
        company.SecondaryColor = string.IsNullOrWhiteSpace(secondary) ? colors.Secondary : secondary.Trim().ToUpperInvariant();
    }

    public async Task UpdateForPlatformAsync(Guid id, UpdatePlatformCompanyDto request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.SingleOrDefaultAsync(row => row.CompanyId == id, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "Company not found.");
        company.CompanyName = request.CompanyName.Trim();
        company.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        company.PrimaryColor = request.PrimaryColor.Trim().ToUpperInvariant();
        company.SecondaryColor = request.SecondaryColor.Trim().ToUpperInvariant();
        company.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SaveNewCompanyAsync(Companies company, User user, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            company.CompanyCode = await NextCompanyCodeAsync(company.CompanyName, company.CreatedAt, cancellationToken);
            try
            {
                await db.InsertCompanyAndFirstAdminAsync(company, user, cancellationToken);
                return;
            }
            catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 } duplicate)
            {
                if (duplicate.Message.Contains("UX_Users_Email", StringComparison.Ordinal))
                    throw new AppException(StatusCodes.Status409Conflict, "The administrator email is already in use.");
                if (!duplicate.Message.Contains("UX_Companies_CompanyCode", StringComparison.Ordinal) || attempt == 4)
                    throw new AppException(StatusCodes.Status409Conflict, "The company code or administrator email is already in use.");
            }
        }
    }

    private async Task<string> NextCompanyCodeAsync(string companyName, DateTime registeredAtUtc, CancellationToken cancellationToken)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(registeredAtUtc, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
        var suffix = $"{local.Month:00}{local.Year % 100:00}";
        var taken = await db.Companies.AsNoTracking()
            .Where(company => company.CompanyCode.Length == 6 && company.CompanyCode.EndsWith(suffix))
            .Select(company => company.CompanyCode)
            .ToListAsync(cancellationToken);
        try
        {
            return SaasCredentials.NextCompanyCode(companyName, registeredAtUtc, taken);
        }
        catch (InvalidOperationException exception)
        {
            throw new AppException(StatusCodes.Status409Conflict, "A company code could not be assigned for this month.", exception);
        }
    }

    private static string TemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@#$%&*";
        const string all = upper + lower + digits + symbols;
        Span<char> chars = stackalloc char[16];
        chars[0] = upper[System.Security.Cryptography.RandomNumberGenerator.GetInt32(upper.Length)];
        chars[1] = lower[System.Security.Cryptography.RandomNumberGenerator.GetInt32(lower.Length)];
        chars[2] = digits[System.Security.Cryptography.RandomNumberGenerator.GetInt32(digits.Length)];
        chars[3] = symbols[System.Security.Cryptography.RandomNumberGenerator.GetInt32(symbols.Length)];
        for (var index = 4; index < chars.Length; index++)
            chars[index] = all[System.Security.Cryptography.RandomNumberGenerator.GetInt32(all.Length)];
        for (var index = chars.Length - 1; index > 0; index--)
        {
            var swap = System.Security.Cryptography.RandomNumberGenerator.GetInt32(index + 1);
            (chars[index], chars[swap]) = (chars[swap], chars[index]);
        }
        return new string(chars);
    }

    public async Task UpdateStatusAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var changed = await db.Companies.Where(company => company.CompanyId == id && company.IsActive != isActive)
            .ExecuteUpdateAsync(update => update.SetProperty(company => company.IsActive, isActive)
                .SetProperty(company => company.AuthVersion, company => company.AuthVersion + 1)
                .SetProperty(company => company.UpdatedAt, now), cancellationToken);
        if (changed == 0 && !await db.Companies.AnyAsync(company => company.CompanyId == id, cancellationToken))
            throw new AppException(StatusCodes.Status404NotFound, "Company not found.");
    }

    private async Task SendVerificationAsync(string email, string companyCode, string token, CancellationToken cancellationToken)
    {
        try
        {
            await mail.SendAsync(email, companyCode, token, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or System.Net.Sockets.SocketException or
            MailKit.Net.Smtp.SmtpCommandException or MailKit.Net.Smtp.SmtpProtocolException or MailKit.ServiceNotConnectedException or
            MailKit.ServiceNotAuthenticatedException or MailKit.Security.AuthenticationException or
            MailKit.Security.SslHandshakeException or TimeoutException)
        {
            logger.LogWarning("Company verification delivery failed ({FailureType}).", exception.GetType().Name);
        }
    }
}
