using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DevTaskHubBackend.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.Tokens;
using OtpNet;

namespace DevTaskHubBackend.Services;

internal static class SaasCredentials
{
    public const string TokenTypeClaim = "tokenType";
    public const string CompanyUser = "CompanyUser";
    public const string PlatformAdmin = "PlatformAdmin";
    public const string CompanyVersionClaim = "companyVersion";
    public const string PlatformTotpPurpose = "DevTaskHub.PlatformAdmin.Totp.v1";

    private static readonly string DummyPasswordHash =
        new PasswordHasher<object>().HashPassword(new object(), NewToken());

    private static readonly (string Primary, string Secondary)[] CompanyColorPairs =
    [
        ("#1D4ED8", "#F59E0B"),
        ("#0F766E", "#FB7185"),
        ("#7C3AED", "#14B8A6"),
        ("#BE123C", "#0284C7"),
        ("#1E3A8A", "#F97316"),
        ("#065F46", "#EAB308"),
        ("#6D28D9", "#22C55E"),
        ("#9A3412", "#38BDF8")
    ];

    public static (string Primary, string Secondary) CompanyColors(Guid companyId)
    {
        var index = Convert.ToInt32(companyId.ToString("N")[..2], 16) % CompanyColorPairs.Length;
        return CompanyColorPairs[index];
    }

    public static string Email(string value) => value.Trim().ToLowerInvariant();
    public static string CompanyCode(string value) => value.Trim().ToUpperInvariant();

    public static string NextCompanyCode(string companyName, DateTime registeredAtUtc, IEnumerable<string> taken)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(
            DateTime.SpecifyKind(registeredAtUtc, DateTimeKind.Utc),
            TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
        var suffix = string.Create(CultureInfo.InvariantCulture, $"{local.Month:00}{local.Year % 100:00}");
        var used = new HashSet<string>(taken, StringComparer.Ordinal);
        var start = NameNumber(companyName);
        for (var offset = 0; offset < 100; offset++)
        {
            var code = $"{(start + offset) % 100:00}{suffix}";
            if (!used.Contains(code))
                return code;
        }

        throw new InvalidOperationException("Every company code for this month is already assigned.");
    }

    private static int NameNumber(string companyName)
    {
        foreach (var character in companyName)
        {
            if (character is >= 'A' and <= 'Z')
                return character - 'A' + 1;
            if (character is >= 'a' and <= 'z')
                return character - 'a' + 1;
        }

        return 1;
    }
    public static string NewToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static string ChallengeHash(long version, string value) => Hash($"{version.ToString(CultureInfo.InvariantCulture)}:{value}");

    public static bool MatchesPassword<T>(T? account, string? hash, string password) where T : class
    {
        if (account is null || string.IsNullOrWhiteSpace(hash))
        {
            _ = new PasswordHasher<object>().VerifyHashedPassword(new object(), DummyPasswordHash, password);
            return false;
        }

        try
        {
            return new PasswordHasher<T>().VerifyHashedPassword(account, hash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool TryTotp(string? secret, string? code, long? lastStep, out long step)
    {
        step = 0;
        if (string.IsNullOrWhiteSpace(secret) || code is not { Length: 6 } ||
            !code.All(char.IsAsciiDigit))
            return false;

        try
        {
            var key = Base32Encoding.ToBytes(secret.Replace(" ", "", StringComparison.Ordinal));
            return key.Length >= 10 &&
                new Totp(key).VerifyTotp(code, out step, new VerificationWindow(previous: 1, future: 1)) &&
                (lastStep is null || step > lastStep.Value);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException)
        {
            return false;
        }
    }

    public static string Sign(IConfiguration configuration, string? audience, IEnumerable<Claim> claims, DateTime expires)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["AppSettings:Token"]!));
        var token = new JwtSecurityToken(configuration["AppSettings:Issuer"], audience, claims,
            expires: expires, signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha512));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static string PlatformAudience(IConfiguration configuration) =>
        string.IsNullOrWhiteSpace(configuration["AppSettings:PlatformAudience"])
            ? $"{configuration["AppSettings:Audience"]}:platform"
            : configuration["AppSettings:PlatformAudience"]!.Trim();
}
