using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OtpNet;

namespace DevTaskHubBackend.Services;

public interface IPlatformAuthServices
{
    Task<PlatformLoginResponseDto?> LoginAsync(PlatformLoginDto request, CancellationToken cancellationToken);
    Task<AuthenticatorSetupDto> SetupAuthenticatorAsync(Guid platformAdminId, CancellationToken cancellationToken);
    Task EnableAuthenticatorAsync(Guid platformAdminId, string code, CancellationToken cancellationToken);
}

public sealed class PlatformAuthServices(MySqlDbContext db, IConfiguration configuration, IDataProtectionProvider protection, IHostEnvironment environment)
    : IPlatformAuthServices
{
    // Concurrent first-time CLI invocations compete for the same primary key.
    private static readonly Guid BootstrapAdminId = new("01a22bd9-770b-762c-939f-377334881d2a");
    private static readonly ConcurrentDictionary<Guid, (string Protected, DateTime Expires)> PendingTotp = new();
    private readonly IDataProtector _totp = protection.CreateProtector(SaasCredentials.PlatformTotpPurpose);

    public async Task<PlatformLoginResponseDto?> LoginAsync(PlatformLoginDto request, CancellationToken cancellationToken)
    {
        var email = SaasCredentials.Email(request.Email);
        var account = await db.PlatformAdmins.AsNoTracking()
            .SingleOrDefaultAsync(admin => admin.Email == email, cancellationToken);
        if (!SaasCredentials.MatchesPassword(account, account?.PasswordHash, request.Password) ||
            account is not { IsActive: true })
            throw InvalidCredentials();

        if (account.TotpSecretProtected is null)
            return SignIn(account, "password");

        if (string.IsNullOrEmpty(request.AuthenticatorCode))
            return null;

        var now = DateTime.UtcNow;
        var claimedAttempt = await db.PlatformAdmins.Where(admin => admin.PlatformAdminId == account.PlatformAdminId &&
            admin.IsActive && (admin.NextMfaAttemptAt == null || admin.NextMfaAttemptAt <= now))
            .ExecuteUpdateAsync(update => update.SetProperty(admin => admin.NextMfaAttemptAt, now.AddSeconds(5)), cancellationToken);
        if (claimedAttempt != 1)
            throw InvalidCredentials();

        string secret;
        try
        {
            secret = _totp.Unprotect(account.TotpSecretProtected);
        }
        catch (CryptographicException)
        {
            throw InvalidCredentials();
        }

        if (!SaasCredentials.TryTotp(secret, request.AuthenticatorCode, account.LastTotpStep, out var step))
            throw InvalidAuthenticator();

        var changed = await db.PlatformAdmins.Where(admin => admin.PlatformAdminId == account.PlatformAdminId &&
                admin.IsActive && admin.TotpSecretProtected == account.TotpSecretProtected &&
                admin.PasswordHash == account.PasswordHash && (admin.LastTotpStep == null || admin.LastTotpStep < step))
            .ExecuteUpdateAsync(update => update.SetProperty(admin => admin.LastTotpStep, step)
                .SetProperty(admin => admin.UpdatedAt, now), cancellationToken);
        if (changed != 1)
            throw InvalidCredentials();

        return SignIn(account, "totp");
    }

    public async Task<AuthenticatorSetupDto> SetupAuthenticatorAsync(Guid platformAdminId, CancellationToken cancellationToken)
    {
        var admin = await ActiveAdminAsync(platformAdminId, cancellationToken);
        if (admin.TotpSecretProtected is not null)
            throw new AppException(StatusCodes.Status409Conflict, "Authenticator is already enabled.");

        var sharedKey = Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));
        PendingTotp[admin.PlatformAdminId] = (_totp.Protect(sharedKey), DateTime.UtcNow.AddMinutes(15));
        var issuer = "DevTask Hub";
        var label = Uri.EscapeDataString($"{issuer}:{admin.Email}");
        return new AuthenticatorSetupDto
        {
            SharedKey = sharedKey,
            AuthenticatorUri = $"otpauth://totp/{label}?secret={sharedKey}&issuer={Uri.EscapeDataString(issuer)}&digits=6"
        };
    }

    public async Task EnableAuthenticatorAsync(Guid platformAdminId, string code, CancellationToken cancellationToken)
    {
        var admin = await ActiveAdminAsync(platformAdminId, cancellationToken);
        if (admin.TotpSecretProtected is not null)
            throw new AppException(StatusCodes.Status409Conflict, "Authenticator is already enabled.");
        if (!PendingTotp.TryGetValue(admin.PlatformAdminId, out var pending) || pending.Expires <= DateTime.UtcNow)
            throw new AppException(StatusCodes.Status400BadRequest, "Run Setup-Authenticator first.");

        string secret;
        try
        {
            secret = _totp.Unprotect(pending.Protected);
        }
        catch (CryptographicException)
        {
            PendingTotp.TryRemove(admin.PlatformAdminId, out _);
            throw new AppException(StatusCodes.Status400BadRequest, "Run Setup-Authenticator first.");
        }

        if (!SaasCredentials.TryTotp(secret, code, null, out var step))
            throw new AppException(StatusCodes.Status400BadRequest, "Invalid authenticator code.");

        var now = DateTime.UtcNow;
        var changed = await db.PlatformAdmins.Where(row => row.PlatformAdminId == admin.PlatformAdminId &&
                row.IsActive && row.TotpSecretProtected == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.TotpSecretProtected, pending.Protected)
                .SetProperty(row => row.LastTotpStep, step)
                .SetProperty(row => row.UpdatedAt, now), cancellationToken);
        PendingTotp.TryRemove(admin.PlatformAdminId, out _);
        if (changed != 1)
            throw new AppException(StatusCodes.Status409Conflict, "Authenticator is already enabled.");
    }

    private async Task<PlatformAdmins> ActiveAdminAsync(Guid platformAdminId, CancellationToken cancellationToken) =>
        await db.PlatformAdmins.AsNoTracking()
            .SingleOrDefaultAsync(admin => admin.PlatformAdminId == platformAdminId && admin.IsActive, cancellationToken)
        ?? throw new AppException(StatusCodes.Status401Unauthorized, "An active system admin is required.");

    private PlatformLoginResponseDto SignIn(PlatformAdmins account, string method)
    {
        var id = account.PlatformAdminId.ToString();
        var expires = DateTime.UtcNow.AddMinutes(15);
        var token = SaasCredentials.Sign(configuration, SaasCredentials.PlatformAudience(configuration),
        [
            new Claim(ClaimTypes.NameIdentifier, id),
            new Claim(ClaimTypes.Name, account.FullName),
            new Claim("platformAdminId", id),
            new Claim("identityType", "platform"),
            new Claim("platformMfa", method),
            new Claim(SaasCredentials.TokenTypeClaim, SaasCredentials.PlatformAdmin)
        ], expires);
        return new PlatformLoginResponseDto(account.PlatformAdminId, account.FullName, token, expires);
    }

    internal async Task BootstrapAsync(CancellationToken cancellationToken)
    {
        var settings = configuration.GetSection("PlatformBootstrap");
        var name = settings["FullName"]?.Trim();
        var email = settings["Email"] is { } address ? SaasCredentials.Email(address) : null;
        var password = settings["Password"];
        var secret = settings["TotpSecret"];

        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 ||
            string.IsNullOrWhiteSpace(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email) ||
            password is not { Length: >= 16 and <= 100 } ||
            !System.Text.RegularExpressions.Regex.IsMatch(password, CompanyRegistrationDto.PasswordPattern))
            throw new InvalidOperationException("Provide a valid platform name, email and password of at least 16 characters.");

        string? protectedSecret = null;
        long? lastStep = null;
        if (!string.IsNullOrWhiteSpace(secret))
        {
            if (secret.Replace(" ", "", StringComparison.Ordinal).TrimEnd('=').Length < 32 ||
                !SaasCredentials.TryTotp(secret, settings["AuthenticatorCode"], null, out var step))
                throw new InvalidOperationException("Provide an enrolled TOTP secret and a current authenticator code.");
            protectedSecret = _totp.Protect(secret);
            lastStep = step;
        }
        else if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("Platform administrator MFA is required.");
        }

        var existing = await db.PlatformAdmins.AsNoTracking().SingleOrDefaultAsync(admin => admin.Email == email, cancellationToken);
        if (existing is not null)
        {
            if (!existing.IsActive || existing.TotpSecretProtected is not null || protectedSecret is null ||
                !SaasCredentials.MatchesPassword(existing, existing.PasswordHash, password))
                throw new InvalidOperationException("A platform administrator already exists. Enrollment requires the current password and a valid TOTP code.");

            var changed = await db.PlatformAdmins.Where(admin => admin.PlatformAdminId == existing.PlatformAdminId &&
                    admin.IsActive && admin.TotpSecretProtected == null && admin.PasswordHash == existing.PasswordHash)
                .ExecuteUpdateAsync(update => update.SetProperty(admin => admin.TotpSecretProtected, protectedSecret)
                    .SetProperty(admin => admin.LastTotpStep, lastStep)
                    .SetProperty(admin => admin.UpdatedAt, DateTime.UtcNow), cancellationToken);
            if (changed != 1)
                throw new InvalidOperationException("The platform administrator changed. Retry enrollment.");
            return;
        }

        if (await db.PlatformAdmins.AnyAsync(cancellationToken))
            throw new InvalidOperationException("A platform administrator already exists.");

        var admin = new PlatformAdmins
        {
            PlatformAdminId = BootstrapAdminId,
            FullName = name,
            Email = email,
            TotpSecretProtected = protectedSecret,
            LastTotpStep = lastStep
        };
        admin.PasswordHash = new PasswordHasher<PlatformAdmins>().HashPassword(admin, password);
        db.PlatformAdmins.Add(admin);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static AppException InvalidCredentials() =>
        new(StatusCodes.Status401Unauthorized, "Invalid email or password.");

    private static AppException InvalidAuthenticator() =>
        new(StatusCodes.Status401Unauthorized, "Invalid authenticator code.");
}
