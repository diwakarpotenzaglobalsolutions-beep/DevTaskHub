
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Helpers;
using DevTaskHubBackend.Middleware;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using QuestPDF.Infrastructure;

const string BootstrapPlatformAdmin = "--bootstrap-platform-admin";
var bootstrapPlatformAdmin = args.Contains(BootstrapPlatformAdmin, StringComparer.Ordinal);
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != BootstrapPlatformAdmin).ToArray());


builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();


builder.Services.AddSwaggerGen(options =>
{
    options.OperationFilter<SaasOpenApiExamples>();
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "DevTaskHub API",
        Version = "v1",
        Description = "Developer Task & Issue Tracker API"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Use a company access token for employee routes or a platform access token for /api/Platform and /api/SystemAdmin routes."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(
                "Bearer", document)] = []
        });
});


builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentTenant, CurrentTenant>();
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("DevTaskHub");
if (builder.Configuration["DataProtection:KeyRingPath"] is { Length: > 0 } keyRingPath)
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
builder.Services.AddScoped<ICompanyVerificationSender, CompanyVerificationSender>();
builder.Services.AddScoped<ICompanyServices, CompanyServices>();
builder.Services.AddScoped<PlatformAuthServices>();
builder.Services.AddScoped<IPlatformAuthServices>(services => services.GetRequiredService<PlatformAuthServices>());
builder.Services.AddScoped<ISystemAdminServices, SystemAdminServices>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    foreach (var (policy, limit, seconds) in new[]
    {
        ("CompanyRegistration", 5, 600),
        ("CompanyVerification", 12, 300),
        ("CompanySignIn", 30, 60),
        ("PlatformSignIn", 8, 300)
    })
    {
        options.AddPolicy(policy, context => RateLimitPartition.GetSlidingWindowLimiter(
            context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown", _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromSeconds(seconds),
                SegmentsPerWindow = 5,
                QueueLimit = 0
            }));
    }
});
builder.Services.AddMySql(
    builder.Configuration,
    builder.Environment);
QuestPDF.Settings.License = LicenseType.Community;

builder.Services.AddScoped<IAuthServices, AuthServices>();
builder.Services.AddScoped<IRoleManageServices, RoleManageServices>();
builder.Services.AddScoped<IProjectServices, ProjectServices>();
builder.Services.AddScoped<ITaskServices, TaskServices>();
builder.Services.AddScoped<IDashboardServices, DashboardServices>();
builder.Services.AddScoped<IActivityLogService, ActivityLogService>();
builder.Services.AddScoped<IAttendanceServices, AttendanceServices>();
builder.Services.AddScoped<ILeaveServices, LeaveServices>();
builder.Services.AddScoped<ILeaveAllocationServices, LeaveAllocationServices>();
builder.Services.AddScoped<ILeaveApplicationServices, LeaveApplicationServices>();
builder.Services.AddScoped<ISalaryManagementServices, SalaryManagementServices>();
builder.Services.AddScoped<ISupportTicketServices, SupportTicketServices>();

var token = builder.Configuration["AppSettings:Token"]
    ?? throw new InvalidOperationException(
        "JWT Token is missing.");

var issuer = builder.Configuration["AppSettings:Issuer"]
    ?? throw new InvalidOperationException(
        "JWT Issuer is missing.");

var audience = builder.Configuration["AppSettings:Audience"]
    ?? throw new InvalidOperationException(
        "JWT Audience is missing.");

if (Encoding.UTF8.GetByteCount(token) < 64)
{
    throw new InvalidOperationException(
        "JWT HS512 signing key must be at least 64 bytes.");
}

var key = new SymmetricSecurityKey(
    Encoding.UTF8.GetBytes(token));

var platformAudience = SaasCredentials.PlatformAudience(builder.Configuration);
if (string.Equals(audience, platformAudience, StringComparison.Ordinal))
{
    throw new InvalidOperationException("Tenant and platform JWT audiences must be distinct.");
}

TokenValidationParameters CreateTokenValidation(string validAudience) => new()
{
    ValidateIssuer = true,
    ValidateAudience = true,
    ValidateLifetime = true,
    ValidateIssuerSigningKey = true,
    ValidIssuer = issuer,
    ValidAudience = validAudience,
    IgnoreTrailingSlashWhenValidatingAudience = false,
    IssuerSigningKey = key,
    ClockSkew = TimeSpan.Zero,
    ValidAlgorithms = [SecurityAlgorithms.HmacSha512]
};

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = CreateTokenValidation(audience);
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var companyId = CurrentTenant.Resolve(context.Principal);
                if (companyId is null ||
                    context.Principal?.FindFirst(SaasCredentials.TokenTypeClaim)?.Value != SaasCredentials.CompanyUser ||
                    !long.TryParse(context.Principal.FindFirst(SaasCredentials.CompanyVersionClaim)?.Value, out var companyVersion) ||
                    !Guid.TryParse(context.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
                    context.Principal.FindFirstValue(ClaimTypes.Role) is not { Length: > 0 } roleName ||
                    userId == Guid.Empty)
                {
                    context.Fail("A valid company claim is required.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<MySqlDbContext>();
                // JWT validation runs before HttpContext.User is set. Bind the lookup to the verified identifiers.
                var users = db.Users.AsNoTracking().IgnoreQueryFilters([MySqlDbContext.TenantFilter]);
                if (!await db.Companies.AsNoTracking().AnyAsync(company => company.CompanyId == companyId &&
                    company.IsActive && company.EmailVerifiedAt != null && company.AuthVersion == companyVersion &&
                    users.Any(user => user.CompanyId == company.CompanyId && user.UserID == userId && user.IsActive &&
                        db.Roles.Any(role => role.RoleId == user.RoleId && role.RoleName == roleName)),
                    context.HttpContext.RequestAborted))
                    context.Fail("The account or company session is unavailable.");
            }
        };
    })
    .AddJwtBearer(PlatformAccess.Scheme, options =>
    {
        options.TokenValidationParameters = CreateTokenValidation(platformAudience);
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<MySqlDbContext>();
                if (!await PlatformAccess.IsActiveAdminAsync(context.Principal, db, context.HttpContext.RequestAborted))
                    context.Fail("An active platform administrator is required.");
            }
        };
    });


builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(PlatformAccess.Policy, policy => policy
        .AddAuthenticationSchemes(PlatformAccess.Scheme).RequireAuthenticatedUser());

    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});


var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (!builder.Environment.IsDevelopment() && allowedOrigins.All(string.IsNullOrWhiteSpace))
{
    throw new InvalidOperationException(
        "Cors:AllowedOrigins is missing. Set the production frontend origin in appsettings.Production.json or Cors__AllowedOrigins__0.");
}

var forwardedHeadersEnabled = builder.Configuration.GetValue("ForwardedHeaders:Enabled", false);
if (forwardedHeadersEnabled)
{
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.SetIsOriginAllowed(origin => IsAllowedFrontendOrigin(origin, builder.Environment.IsDevelopment(), allowedOrigins))
        .AllowAnyHeader()
        .AllowAnyMethod();
    });
});

builder.Services.AddSingleton<IGitHubOwnershipVerifier, PublicProfileGitHubOwnershipVerifier>();
builder.Services.AddHttpClient<IGitHubService, GitHubService>(
    client =>
    {
        client.BaseAddress = new Uri("https://api.github.com/");

        client.DefaultRequestHeaders.Add(
            "User-Agent", "DevTaskHub");

        client.DefaultRequestHeaders.Add(
            "Accept", "application/vnd.github+json");

        client.DefaultRequestHeaders.Add(
            "X-GitHub-Api-Version", "2026-03-10");

        client.Timeout = TimeSpan.FromSeconds(15);
    });

var app = builder.Build();

if (bootstrapPlatformAdmin)
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<PlatformAuthServices>().BootstrapAsync(CancellationToken.None);
    Console.WriteLine("Platform administrator provisioned.");
    return;
}

if (forwardedHeadersEnabled)
{
    app.UseForwardedHeaders();
}

// Global Exception Middleware
app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint(
        "/swagger/v1/swagger.json",
        "DevTaskHub API v1");

    options.RoutePrefix = "swagger";
    options.EnablePersistAuthorization();
});


if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
            {
                var address = unicast.Address;
                if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address))
                {
                    continue;
                }

                Console.WriteLine($"DevTaskHub phone URL: http://{address}:5187");
            }
        }
    });
}


app.UseRouting();
app.UseCors("Frontend");

app.UseAuthentication();
app.UseRateLimiter();


app.UseAuthorization();


app.MapControllers();

app.Run();

static bool IsAllowedFrontendOrigin(string origin, bool isDevelopment, string[] allowedOrigins)
{
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
    {
        return false;
    }

    if (isDevelopment && uri.Host is "localhost" or "127.0.0.1")
    {
        return true;
    }

    foreach (var allowedOrigin in allowedOrigins)
    {
        if (string.IsNullOrWhiteSpace(allowedOrigin)
            || !Uri.TryCreate(allowedOrigin.Trim(), UriKind.Absolute, out var allowed))
        {
            continue;
        }

        if (string.Equals(allowed.Scheme, uri.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(allowed.Host, uri.Host, StringComparison.OrdinalIgnoreCase)
            && allowed.Port == uri.Port)
        {
            return true;
        }
    }

    return false;
}
