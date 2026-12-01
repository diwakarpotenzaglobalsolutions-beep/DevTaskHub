using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MySql.Data.MySqlClient;
using OtpNet;
using Xunit;

namespace DevTaskHubBackend.Tests;

public sealed class SaasLifecycleTests
{
    private const string Password = "Test-registration1!";
    private const string PlatformPassword = "Test-platform-owner1!";

    [LocalMySqlFact]
    public async Task RegistrationVerificationAndAuthenticationWorkAcrossTheDatabaseAndHttpPipeline()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var ct = timeout.Token;
        var settings = new ConfigurationBuilder().AddUserSecrets<MySqlDbContextFactory>()
            .AddEnvironmentVariables().Build();
        var connection = new MySqlConnectionStringBuilder(settings.GetConnectionString("MySqlConnection"));
        Assert.Contains(connection.Server, new[] { "127.0.0.1", "localhost", "::1" });
        connection.Database = $"DevTaskHubSaasTest_{Guid.NewGuid():N}";
        var keyRing = Directory.CreateTempSubdirectory("DevTaskHubSaasKeys-");
        var options = new DbContextOptionsBuilder<MySqlDbContext>()
            .UseMySQL(connection.ConnectionString, mysql => mysql.EnableRetryOnFailure())
            .AddInterceptors(new EntityWriteInterceptor()).Options;
        await using var db = new MySqlDbContext(options);
        try
        {
            await db.Database.MigrateAsync(ct);
            var mail = new RecordingMail();
            var companies = new CompanyServices(db, new Tenant(null), mail, NullLogger<CompanyServices>.Instance);
            var first = await companies.RegisterAsync(Registration("alpha", "alpha-admin@example.test"), ct);
            var second = await companies.RegisterAsync(Registration("BETA", "beta-admin@example.test"), ct);
            var suffix = IndiaMonthYear();
            Assert.Equal($"01{suffix}", first.CompanyCode);
            Assert.Equal($"02{suffix}", second.CompanyCode);
            var pending = await db.Companies.AsNoTracking().SingleAsync(row => row.CompanyId == first.CompanyId, ct);
            Assert.Null(pending.EmailVerifiedAt);
            Assert.Equal(64, pending.VerificationTokenHash!.Length);
            Assert.NotEqual(mail.Tokens[first.CompanyCode], pending.VerificationTokenHash);
            await using (var company = new MySqlDbContext(options, new Tenant(first.CompanyId)))
            {
                var admin = await company.Users.AsNoTracking().SingleAsync(ct);
                Assert.Equal(UserRoles.AdminId, admin.RoleId);
                Assert.Equal(first.CompanyId, admin.CompanyId);
                Assert.NotEqual(Password, admin.PasswordHash);
            }

            var anotherA = await companies.RegisterAsync(Registration("AlPhA", "different-admin@example.test"), ct);
            Assert.Equal($"03{suffix}", anotherA.CompanyCode);
            var duplicateAdmin = await Assert.ThrowsAsync<AppException>(() =>
                companies.RegisterAsync(Registration("ROLLBACK", "alpha-admin@example.test"), ct));
            Assert.Equal(409, duplicateAdmin.StatusCode);
            Assert.False(await db.Companies.AnyAsync(row => row.CompanyName.StartsWith("ROLLBACK"), ct));
            async Task<int> RegisterConcurrent(string email)
            {
                await using var writer = new MySqlDbContext(options);
                var service = new CompanyServices(writer, new Tenant(null), new RecordingMail(), NullLogger<CompanyServices>.Instance);
                try
                {
                    await service.RegisterAsync(Registration("RACE", email), ct);
                    return 201;
                }
                catch (AppException exception)
                {
                    return exception.StatusCode;
                }
            }
            var concurrent = await Task.WhenAll(RegisterConcurrent("race1@example.test"), RegisterConcurrent("race2@example.test"));
            Assert.Equal(new[] { 201, 201 }, concurrent.Order());
            var raceCodes = await db.Companies.Where(row => row.CompanyName.StartsWith("RACE")).Select(row => row.CompanyCode).ToListAsync(ct);
            Assert.Equal(new[] { $"18{suffix}", $"19{suffix}" }, raceCodes.Order());

            var bootstrapSecret = KeyGeneration.GenerateRandomKey(20);
            var bootstrapTotp = new Totp(bootstrapSecret);
            await AvoidTotpBoundary(ct);
            using (var bootstrap = StartApp(connection.ConnectionString, keyRing.FullName, "--bootstrap-platform-admin", new()
            {
                ["PlatformBootstrap__FullName"] = "Test Platform Owner",
                ["PlatformBootstrap__Email"] = "owner@example.test",
                ["PlatformBootstrap__Password"] = PlatformPassword,
                ["PlatformBootstrap__TotpSecret"] = Base32Encoding.ToString(bootstrapSecret),
                ["PlatformBootstrap__AuthenticatorCode"] = bootstrapTotp.ComputeTotp(DateTime.UtcNow.AddSeconds(-30))
            }))
            {
                await bootstrap.WaitForExitAsync(ct);
                Assert.True(bootstrap.ExitCode == 0, await bootstrap.StandardError.ReadToEndAsync(ct));
            }

            using var server = StartApp(connection.ConnectionString, keyRing.FullName, "--urls=http://127.0.0.1:0");
            try
            {
                var address = await ReadListeningAddressAsync(server, ct);
                using var http = new HttpClient { BaseAddress = address };
                using (var swagger = await http.GetAsync("/swagger/v1/swagger.json", ct))
                {
                    Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
                    Assert.Contains("requiresAuthenticator", await swagger.Content.ReadAsStringAsync(ct));
                }

                var loginRequest = new { companyCode = first.CompanyCode, email = "alpha-admin@example.test", password = Password };
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.Unauthorized, ct, loginRequest);
                var verification = new { companyCode = first.CompanyCode, token = mail.Tokens[first.CompanyCode] };
                await SendAsync(http, HttpMethod.Post, "/api/Company/Verify-Email", HttpStatusCode.NoContent, ct, verification);
                await SendAsync(http, HttpMethod.Post, "/api/Company/Verify-Email", HttpStatusCode.BadRequest, ct, verification);
                var oldBetaToken = mail.Tokens[second.CompanyCode];
                await db.Companies.Where(row => row.CompanyId == second.CompanyId).ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.VerificationExpiresAt, DateTime.UtcNow.AddMinutes(-1))
                    .SetProperty(row => row.VerificationSentAt, DateTime.UtcNow.AddMinutes(-3)), ct);
                await SendAsync(http, HttpMethod.Post, "/api/Company/Verify-Email", HttpStatusCode.BadRequest, ct,
                    new { companyCode = second.CompanyCode, token = oldBetaToken });
                await companies.ResendVerificationAsync(new() { CompanyCode = second.CompanyCode, CompanyEmail = "beta@example.test" }, ct);
                Assert.NotEqual(oldBetaToken, mail.Tokens[second.CompanyCode]);
                await companies.ResendVerificationAsync(new() { CompanyCode = second.CompanyCode, CompanyEmail = "beta@example.test" }, ct);
                Assert.Equal(4, mail.Deliveries);
                await companies.VerifyEmailAsync(new() { CompanyCode = second.CompanyCode, Token = mail.Tokens[second.CompanyCode] }, ct);

                var companyLogin = (await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.OK, ct, loginRequest))
                    .GetProperty("data");
                var companyJwt = companyLogin.GetProperty("token").GetString()!;
                var initialRefresh = companyLogin.GetProperty("refreshToken").GetString()!;
                AssertClaim(companyJwt, "companyId", first.CompanyId.ToString());
                AssertClaim(companyJwt, "tokenType", "CompanyUser");
                Assert.Equal("Admin", companyLogin.GetProperty("role").GetString());
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.Unauthorized, ct,
                    new { companyCode = second.CompanyCode, email = "alpha-admin@example.test", password = Password });
                var ownCompany = await SendAsync(http, HttpMethod.Get, $"/api/Company/Get-My-Company?companyId={second.CompanyId}",
                    HttpStatusCode.OK, ct, bearer: companyJwt);
                Assert.Equal(first.CompanyId, ownCompany.GetProperty("companyId").GetGuid());
                await SendAsync(http, HttpMethod.Get, "/api/Platform/Get-Companies", HttpStatusCode.Unauthorized, ct, bearer: companyJwt);

                var platformChallenge = await SendAsync(http, HttpMethod.Post, "/api/PlatformAuth/Login", HttpStatusCode.Accepted, ct,
                    new { email = "owner@example.test", password = PlatformPassword });
                Assert.True(platformChallenge.GetProperty("requiresAuthenticator").GetBoolean());
                var platformLogin = await SendAsync(http, HttpMethod.Post, "/api/PlatformAuth/Login", HttpStatusCode.OK, ct,
                    new { email = "owner@example.test", password = PlatformPassword, authenticatorCode = bootstrapTotp.ComputeTotp() });
                var platformJwt = platformLogin.GetProperty("token").GetString()!;
                AssertClaim(platformJwt, "tokenType", "PlatformAdmin");
                Assert.DoesNotContain(new JwtSecurityTokenHandler().ReadJwtToken(platformJwt).Claims, claim => claim.Type == "companyId");
                await SendAsync(http, HttpMethod.Get, "/api/Company/Get-My-Company", HttpStatusCode.Unauthorized, ct, bearer: platformJwt);
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Setup-Authenticator", HttpStatusCode.Unauthorized, ct, bearer: platformJwt);
                var listed = await SendAsync(http, HttpMethod.Get, $"/api/Platform/Get-Companies?search={first.CompanyCode}&isActive=true",
                    HttpStatusCode.OK, ct, bearer: platformJwt);
                Assert.Equal(1, listed.EnumerateArray().Single().GetProperty("employeeCount").GetInt32());

                var refreshed = (await SendAsync(http, HttpMethod.Post, "/api/Auth/Refresh-Token", HttpStatusCode.OK, ct,
                    new { refreshToken = initialRefresh })).GetProperty("data");
                AssertClaim(refreshed.GetProperty("token").GetString()!, "companyId", first.CompanyId.ToString());
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Refresh-Token", HttpStatusCode.Unauthorized, ct,
                    new { refreshToken = initialRefresh });
                var setup = await SendAsync(http, HttpMethod.Post, "/api/Auth/Setup-Authenticator",
                    HttpStatusCode.OK, ct, bearer: companyJwt);
                var secret = new Totp(Base32Encoding.ToBytes(setup.GetProperty("data").GetProperty("sharedKey").GetString()!));
                await AvoidTotpBoundary(ct);
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Enable-Authenticator", HttpStatusCode.OK, ct,
                    new { code = secret.ComputeTotp(DateTime.UtcNow.AddSeconds(-30)) }, companyJwt);
                var challenge = await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.Accepted, ct, loginRequest);
                Assert.False(challenge.TryGetProperty("token", out _));
                var challengeToken = challenge.GetProperty("challengeToken").GetString();
                var otp = secret.ComputeTotp();
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Verify-Authenticator", HttpStatusCode.Unauthorized, ct,
                    new { companyCode = second.CompanyCode, challengeToken, authenticatorCode = otp });
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Verify-Authenticator", HttpStatusCode.OK, ct,
                    new { companyCode = first.CompanyCode, challengeToken, authenticatorCode = otp });
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Verify-Authenticator", HttpStatusCode.Unauthorized, ct,
                    new { companyCode = first.CompanyCode, challengeToken, authenticatorCode = otp });
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.Unauthorized, ct,
                    new { loginRequest.companyCode, loginRequest.email, loginRequest.password, authenticatorCode = otp });
                var inline = await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.OK, ct,
                    new
                    {
                        loginRequest.companyCode, loginRequest.email, loginRequest.password,
                        authenticatorCode = secret.ComputeTotp(DateTime.UtcNow.AddSeconds(30))
                    });
                var complete = inline.GetProperty("data");

                var suspendedJwt = complete.GetProperty("token").GetString()!;
                var suspendedRefresh = complete.GetProperty("refreshToken").GetString()!;
                var statusPath = $"/api/Platform/Update-Company-Status/{first.CompanyId}";
                await SendAsync(http, HttpMethod.Put, statusPath, HttpStatusCode.NoContent, ct, new { isActive = false }, platformJwt);
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.Unauthorized, ct, loginRequest);
                await SendAsync(http, HttpMethod.Get, "/api/Company/Get-My-Company", HttpStatusCode.Unauthorized, ct, bearer: suspendedJwt);
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Refresh-Token", HttpStatusCode.Unauthorized, ct,
                    new { refreshToken = suspendedRefresh });
                await SendAsync(http, HttpMethod.Put, statusPath, HttpStatusCode.NoContent, ct, new { isActive = true }, platformJwt);
                await SendAsync(http, HttpMethod.Get, "/api/Company/Get-My-Company", HttpStatusCode.Unauthorized, ct, bearer: suspendedJwt);
                await SendAsync(http, HttpMethod.Post, "/api/Auth/Refresh-Token", HttpStatusCode.Unauthorized, ct,
                    new { refreshToken = suspendedRefresh });
            }
            finally
            {
                if (!server.HasExited)
                {
                    server.Kill(entireProcessTree: true);
                    await server.WaitForExitAsync();
                }
            }
        }
        finally
        {
            try
            {
                await db.Database.EnsureDeletedAsync();
            }
            finally
            {
                keyRing.Delete(recursive: true);
            }
        }
    }

    internal static Process StartApp(string connection, string keyRing, string argument, Dictionary<string, string>? extra = null)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(typeof(MySqlDbContext).Assembly.Location);
        start.ArgumentList.Add(argument);
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["ConnectionStrings__MySqlConnection"] = connection;
        start.Environment["AppSettings__Token"] = new string('t', 64);
        start.Environment["AppSettings__Issuer"] = "DevTaskHubSaasTests";
        start.Environment["AppSettings__Audience"] = "DevTaskHubSaasTestsTenant";
        start.Environment["AppSettings__PlatformAudience"] = "DevTaskHubSaasTestsPlatform";
        start.Environment["DataProtection__KeyRingPath"] = keyRing;
        start.Environment["Logging__LogLevel__Default"] = "Warning";
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        if (extra is not null)
            foreach (var (key, value) in extra)
                start.Environment[key] = value;
        return Process.Start(start) ?? throw new InvalidOperationException("Could not start the API.");
    }

    internal static async Task<Uri> ReadListeningAddressAsync(Process server, CancellationToken ct)
    {
        const string prefix = "Now listening on: ";
        while (await server.StandardOutput.ReadLineAsync(ct) is { } line)
        {
            var offset = line.IndexOf(prefix, StringComparison.Ordinal);
            if (offset >= 0)
            {
                _ = server.StandardOutput.ReadToEndAsync();
                _ = server.StandardError.ReadToEndAsync();
                return new Uri(line[(offset + prefix.Length)..]);
            }
        }
        throw new InvalidOperationException(await server.StandardError.ReadToEndAsync(ct));
    }

    internal static async Task<JsonElement> SendAsync(HttpClient client, HttpMethod method, string path, HttpStatusCode status,
        CancellationToken ct, object? body = null, string? bearer = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (bearer is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        using var response = await client.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        Assert.True(response.StatusCode == status, $"{method} {path}: expected {status}, got {response.StatusCode}: {text}");
        if (string.IsNullOrEmpty(text))
            return default;
        using var json = JsonDocument.Parse(text);
        return json.RootElement.Clone();
    }

    private static async Task AvoidTotpBoundary(CancellationToken cancellationToken)
    {
        var seconds = DateTime.UtcNow.Second % 30;
        if (seconds >= 26)
            await Task.Delay(TimeSpan.FromSeconds(31 - seconds), cancellationToken);
    }

    private static string IndiaMonthYear()
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
        return $"{local.Month:00}{local.Year % 100:00}";
    }

    private static CompanyRegistrationDto Registration(string code, string adminEmail) => new()
    {
        CompanyName = $"{code} Technologies", CompanyEmail = $"{code.ToLowerInvariant()}@example.test",
        AdminFullName = "Company Owner", AdminEmail = adminEmail, Password = Password
    };

    private static void AssertClaim(string token, string type, string value) =>
        Assert.Contains(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims, claim => claim.Type == type && claim.Value == value);

    private sealed record Tenant(Guid? CompanyId) : ICurrentTenant;

    private sealed class RecordingMail : ICompanyVerificationSender
    {
        public Dictionary<string, string> Tokens { get; } = [];
        public int Deliveries { get; private set; }
        public bool ExposeTokenForLocalTesting => false;
        public void EnsureConfigured() { }
        public Task SendAsync(string email, string companyCode, string token, CancellationToken cancellationToken)
        {
            Deliveries++;
            Tokens[companyCode] = token;
            return Task.CompletedTask;
        }
    }
}
