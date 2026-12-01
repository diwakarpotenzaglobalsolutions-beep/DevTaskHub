using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using MySql.Data.MySqlClient;
using Xunit;

namespace DevTaskHubBackend.Tests;

public class TenantIsolationTests
{
    [Fact]
    public void CurrentTenantRequiresAnAuthenticatedIdentityAndOneNonEmptyCompanyClaim()
    {
        var companyId = Guid.CreateVersion7();
        var http = new DefaultHttpContext();
        var tenant = new CurrentTenant(new HttpContextAccessor { HttpContext = http });

        Assert.Null(tenant.CompanyId);
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("companyId", companyId.ToString())]));
        Assert.Null(tenant.CompanyId);
        http.User = Principal(new Claim("companyId", "invalid"));
        Assert.Null(tenant.CompanyId);
        http.User = Principal(new Claim("companyId", Guid.Empty.ToString()));
        Assert.Null(tenant.CompanyId);
        var claim = new Claim("companyId", companyId.ToString());
        http.User = Principal(claim, new Claim("companyId", Guid.CreateVersion7().ToString()));
        Assert.Null(tenant.CompanyId);
        http.User = Principal(claim);
        Assert.Equal(companyId, tenant.CompanyId);
    }

    [LocalMySqlFact]
    public async Task TwoCompaniesAreIsolatedByQueriesWritesAndForeignKeys()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<MySqlDbContextFactory>()
            .AddEnvironmentVariables()
            .Build();
        var connection = new MySqlConnectionStringBuilder(configuration.GetConnectionString("MySqlConnection"));
        Assert.Contains(connection.Server, new[] { "localhost", "127.0.0.1", "::1" });
        connection.Database = $"DevTaskHubTenantTest_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<MySqlDbContext>()
            .UseMySQL(connection.ConnectionString)
            .AddInterceptors(new EntityWriteInterceptor())
            .Options;

        await using var noTenant = new MySqlDbContext(options);
        try
        {
            await noTenant.Database.MigrateAsync();
            Assert.Contains(await noTenant.Database.GetAppliedMigrationsAsync(),
                name => name.EndsWith("_EnforceMultiTenantFoundation", StringComparison.Ordinal));
            Assert.Empty(await noTenant.PlatformAdmins.ToListAsync());
            Assert.Equal(UserRoles.All.Length, await noTenant.Roles.CountAsync());
            var scopedTypes = noTenant.Model.GetEntityTypes()
                .Where(type => typeof(ICompanyScoped).IsAssignableFrom(type.ClrType)).ToArray();
            Assert.Equal(16, scopedTypes.Length);
            foreach (var type in scopedTypes)
            {
                var company = type.FindProperty(nameof(ICompanyScoped.CompanyId))!;
                Assert.False(company.IsNullable);
                Assert.Contains(type.GetForeignKeys(), key => key.PrincipalEntityType.ClrType == typeof(Companies)
                    && key.DeleteBehavior == DeleteBehavior.Restrict && key.Properties.Contains(company));
                Assert.All(type.GetForeignKeys().Where(key => typeof(ICompanyScoped)
                    .IsAssignableFrom(key.PrincipalEntityType.ClrType)), key => Assert.Contains(company, key.Properties));
            }

            var first = new Companies { CompanyName = "Company A", CompanyCode = "ACME", Email = "a@example.test", EmailVerifiedAt = DateTime.UtcNow };
            var second = new Companies { CompanyName = "Company B", CompanyCode = "BETA", Email = "b@example.test", EmailVerifiedAt = DateTime.UtcNow };
            noTenant.Companies.AddRange(first, second);
            await noTenant.SaveChangesAsync();

            await using var companyA = new MySqlDbContext(options, new TestTenant(first.CompanyId));
            await using var companyB = new MySqlDbContext(options, new TestTenant(second.CompanyId));
            var a = await AddCompanyRecords(companyA, "a");
            var b = await AddCompanyRecords(companyB, "b");
            Assert.Equal(first.CompanyId, a.User.CompanyId);
            Assert.Equal(second.CompanyId, b.Project.CompanyId);
            Assert.Equal(first.CompanyId, a.Task.CompanyId);
            Assert.Equal(a.Project.ProjectId, await companyA.Projects.Select(p => p.ProjectId).SingleAsync());
            Assert.Equal(b.Task.TaskId, await companyB.Tasks.Select(t => t.TaskId).SingleAsync());
            Assert.Empty(await noTenant.Users.ToListAsync());
            Assert.Empty(await noTenant.Tasks.ToListAsync());

            a.Task.IsDeleted = true;
            await companyA.SaveChangesAsync();
            Assert.Empty(await companyA.Tasks.ToListAsync());
            Assert.Equal(a.Task.TaskId, await companyA.Tasks.IgnoreQueryFilters(["SoftDelete"]).Select(t => t.TaskId).SingleAsync());
            Assert.Empty(await noTenant.Tasks.IgnoreQueryFilters(["SoftDelete"]).ToListAsync());

            Assert.Equal(0, await companyA.LeaveTypes.Where(x => x.LeaveTypeId == b.Leave.LeaveTypeId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Name, "changed")));
            Assert.Equal(0, await companyA.LeaveTypes.Where(x => x.LeaveTypeId == b.Leave.LeaveTypeId).ExecuteDeleteAsync());
            Assert.Equal(0, await noTenant.LeaveTypes.ExecuteDeleteAsync());

            await using var writeContext = new MySqlDbContext(options, new TestTenant(first.CompanyId));
            var forged = new LeaveTypes { CompanyId = first.CompanyId, LeaveTypeId = b.Leave.LeaveTypeId };
            writeContext.Attach(forged);
            forged.Name = "cross-company update";
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => writeContext.SaveChangesAsync());
            writeContext.ChangeTracker.Clear();
            writeContext.Remove(forged);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => writeContext.SaveChangesAsync());
            writeContext.ChangeTracker.Clear();
            var owned = await writeContext.LeaveTypes.SingleAsync();
            owned.CompanyId = second.CompanyId;
            await Assert.ThrowsAsync<InvalidOperationException>(() => writeContext.SaveChangesAsync());
            writeContext.ChangeTracker.Clear();
            var comment = new TaskComment { TaskId = a.Task.TaskId, UserId = a.User.UserID, Comment = "Original" };
            writeContext.TaskComments.Add(comment);
            await writeContext.SaveChangesAsync();
            comment.CompanyId = second.CompanyId;
            await Assert.ThrowsAsync<AppException>(() => writeContext.SaveChangesAsync());
            writeContext.ChangeTracker.Clear();
            writeContext.LeaveTypes.Add(new LeaveTypes { Name = "wrong company", CompanyId = second.CompanyId });
            await Assert.ThrowsAsync<AppException>(() => writeContext.SaveChangesAsync());
            writeContext.ChangeTracker.Clear();

            writeContext.Tasks.Add(new Tasks { Title = "cross-company project", ProjectId = b.Project.ProjectId, CreatedByUserId = a.User.UserID });
            var foreignKey = await Assert.ThrowsAsync<DbUpdateException>(() => writeContext.SaveChangesAsync());
            Assert.Equal(1452, Assert.IsType<MySqlException>(foreignKey.InnerException).Number);
            writeContext.ChangeTracker.Clear();
            var bulkForeignKey = await Assert.ThrowsAsync<MySqlException>(() => writeContext.Tasks
                .IgnoreQueryFilters(["SoftDelete"]).Where(task => task.TaskId == a.Task.TaskId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(task => task.ProjectId, b.Project.ProjectId)));
            Assert.Equal(1452, bulkForeignKey.Number);
            writeContext.Projects.Add(new Projects { ProjectName = "cross-company user", CreatedByUserId = a.User.UserID, AssignedToUserId = b.User.UserID });
            foreignKey = await Assert.ThrowsAsync<DbUpdateException>(() => writeContext.SaveChangesAsync());
            Assert.Equal(1452, Assert.IsType<MySqlException>(foreignKey.InnerException).Number);

            noTenant.LeaveTypes.Add(new LeaveTypes { Name = "unauthenticated" });
            await Assert.ThrowsAsync<AppException>(() => noTenant.SaveChangesAsync());
            noTenant.ChangeTracker.Clear();
            Assert.Equal("Annual", await companyB.LeaveTypes.Select(x => x.Name).SingleAsync());

            var authConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AppSettings:Token"] = new string('k', 64),
                ["AppSettings:Audience"] = "tenant-test",
                ["AppSettings:Issuer"] = "tenant-test"
            }).Build();
            var auth = new AuthServices(noTenant, authConfig, new TestEnvironment());
            var login = await auth.LoginAsync(new LoginDto { CompanyCode = second.CompanyCode, Email = b.User.Email, Password = "test-password" }, default);
            Assert.Equal(second.CompanyId.ToString(), new JwtSecurityTokenHandler().ReadJwtToken(login.Token)
                .Claims.Single(claim => claim.Type == "companyId").Value);
            Assert.NotNull(await auth.RefreshTokenAsync(new RefreshTokenDto { RefreshToken = login.RefreshToken }));

            var tenantAuth = new AuthServices(companyA, authConfig, new TestEnvironment());
            var registered = await tenantAuth.RegisterUserAsync(a.User.UserID, new RegisterRequestDto
            {
                FullName = "New developer", Email = "new-developer@example.test", Password = "Test-password1!",
                PhoneNumber = "5555550123"
            });
            var addedUser = await companyA.Users.SingleAsync(user => user.UserID == registered.UserId);
            Assert.Equal(first.CompanyId, addedUser.CompanyId);
            Assert.Equal(UserRoles.DeveloperId, addedUser.RoleId);
            Assert.False(await companyB.Users.AnyAsync(user => user.UserID == registered.UserId));
            addedUser.ManagerId = a.User.UserID;
            await companyA.SaveChangesAsync();
            Assert.Equal(a.User.UserID, await companyA.Users.Where(user => user.UserID == registered.UserId)
                .Select(user => user.ManagerId).SingleAsync());
        }
        finally
        {
            await noTenant.Database.EnsureDeletedAsync();
        }
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    private static async Task<(User User, Projects Project, Tasks Task, LeaveTypes Leave)> AddCompanyRecords(
        MySqlDbContext context, string prefix)
    {
        var user = new User
        {
            UserID = Guid.CreateVersion7(), FullName = prefix, Email = $"{prefix}@example.test",
            RoleId = UserRoles.AdminId, PhoneNumber = "12345", GitHubId = 101
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, "test-password");
        var project = new Projects
        {
            ProjectId = Guid.CreateVersion7(), ProjectName = prefix, CreatedByUserId = user.UserID,
            AssignedToUserId = user.UserID, GitHubOwner = "test", GitHubRepoName = "same-repository"
        };
        var task = new Tasks { ProjectId = project.ProjectId, CreatedByUserId = user.UserID, Title = prefix };
        var leave = new LeaveTypes { Name = "Annual" };
        context.AddRange(user, project, task, leave);
        await context.SaveChangesAsync();
        return (user, project, task, leave);
    }

    private sealed record TestTenant(Guid? CompanyId) : ICurrentTenant;

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = "Development";
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

public sealed class LocalMySqlFactAttribute : FactAttribute
{
    public LocalMySqlFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("DEVTASKHUB_MYSQL_TESTS") != "1")
            Skip = "Set DEVTASKHUB_MYSQL_TESTS=1 to run against a temporary local MySQL database.";
    }
}
