using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySql.Data.MySqlClient;
using UglyToad.PdfPig;
using Xunit;

namespace DevTaskHubBackend.Tests;

public sealed class TenantBusinessModulesTests
{
    private const string Password = "Test-password123!";
    private static readonly DateOnly AttendanceDate = new(2025, 1, 6);

    [Fact]
    public async Task GitHubRepositoryRequestsDoNotUseTheSharedProfileCredential()
    {
        using var http = new HttpClient(new PublicGitHubHandler()) { BaseAddress = new Uri("https://api.github.com/") };
        await using var db = new MySqlDbContext(new DbContextOptionsBuilder<MySqlDbContext>().Options);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GitHub:Token"] = "profile-only-fixture"
        }).Build();
        var gitHub = new GitHubService(http, db, new ActivityLogService(db), new PublicProfileGitHubOwnershipVerifier(), config);
        await gitHub.GetGitHubProfileAsync("example-user", default);
        var repositories = await gitHub.GetPublicRepositoriesAsync("example-user", 1, 10);
        Assert.Equal("public-repo", Assert.Single(repositories.Items).Name);
    }

    [LocalMySqlFact]
    public async Task BusinessApisKeepCompanyAndRoleBoundaries()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var ct = timeout.Token;
        var settings = new ConfigurationBuilder().AddUserSecrets<MySqlDbContextFactory>().AddEnvironmentVariables().Build();
        var connection = new MySqlConnectionStringBuilder(settings.GetConnectionString("MySqlConnection"));
        Assert.Contains(connection.Server, new[] { "127.0.0.1", "localhost", "::1" });
        connection.Database = $"DevTaskHubModulesTest_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<MySqlDbContext>().UseMySQL(connection.ConnectionString)
            .AddInterceptors(new EntityWriteInterceptor()).Options;
        var files = Directory.CreateTempSubdirectory("DevTaskHubModuleFiles-");

        await using var unscoped = new MySqlDbContext(options);
        try
        {
            await unscoped.Database.MigrateAsync(ct);
            var companyA = new Companies { CompanyCode = "ALPHATEST", CompanyName = "Alpha Technologies", Email = "a@example.test",
                EmailVerifiedAt = DateTime.UtcNow };
            var companyB = new Companies { CompanyCode = "BETATEST", CompanyName = "Beta Industries", Email = "b@example.test",
                EmailVerifiedAt = DateTime.UtcNow };
            unscoped.Companies.AddRange(companyA, companyB);
            await unscoped.SaveChangesAsync(ct);
            var a = await SeedAsync(options, companyA, extraDeveloper: true, ct);
            var b = await SeedAsync(options, companyB, extraDeveloper: false, ct);
            Assert.False(await unscoped.Tasks.AnyAsync(ct));
            Assert.False(await unscoped.SalarySlips.AnyAsync(ct));
            Assert.False(await unscoped.LeaveRequests.AnyAsync(ct));
            Assert.False(await unscoped.SupportTicketComments.AnyAsync(ct));

            var webRoot = files.CreateSubdirectory("legacy");
            var legacy = webRoot.CreateSubdirectory("profile-images");
            var legacyFile = $"{Guid.CreateVersion7():D}.png";
            var legacyUrl = $"/profile-images/{legacyFile}";
            var png = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a5XQAAAAASUVORK5CYII=");
            await File.WriteAllBytesAsync(Path.Combine(legacy.FullName, legacyFile), png, ct);
            await using (var db = new MySqlDbContext(options, new Tenant(companyA.CompanyId)))
            {
                var user = await db.Users.SingleAsync(user => user.UserID == a.Developer.UserID, ct);
                user.ProfileImage = legacyUrl;
                await db.SaveChangesAsync(ct);
            }

            var privateImages = files.CreateSubdirectory("private");
            using var server = SaasLifecycleTests.StartApp(connection.ConnectionString, files.CreateSubdirectory("keys").FullName,
                "--urls=http://127.0.0.1:0", new()
                {
                    ["ASPNETCORE_WEBROOT"] = webRoot.FullName,
                    ["ProfileImages__StoragePath"] = privateImages.FullName
                });
            try
            {
                using var http = new HttpClient { BaseAddress = await SaasLifecycleTests.ReadListeningAddressAsync(server, ct) };
                var admin = await Login(http, a, a.Admin, ct);
                var hr = await Login(http, a, a.Hr, ct);
                var manager = await Login(http, a, a.Manager, ct);
                var developer = await Login(http, a, a.Developer, ct);
                var otherDeveloper = await Login(http, a, a.OtherDeveloper!, ct);
                var foreignDeveloper = await Login(http, b, b.Developer, ct);
                var foreignManager = await Login(http, b, b.Manager, ct);
                var foreignHr = await Login(http, b, b.Hr, ct);
                var foreignAdmin = await Login(http, b, b.Admin, ct);

                await CheckUsersAndWorkAsync(http, a, b, admin, hr, manager, developer, ct);
                await CheckAttendanceAndLeaveAsync(http, a, b, hr, manager, developer, ct);
                await CheckSalaryAsync(http, a, b, hr, developer, foreignDeveloper, ct);
                var ticketA = await CheckSupportAsync(http, a, b, admin, hr, developer, otherDeveloper, foreignDeveloper, foreignManager, foreignHr, ct);
                await CheckPhotosAsync(http, a, b, developer, foreignDeveloper, legacyUrl, png, privateImages, ct);
                await CheckDashboardAsync(http, admin, hr, manager, developer, foreignAdmin, ct);

                await using (var db = new MySqlDbContext(options, new Tenant(companyB.CompanyId)))
                {
                    db.SupportTicketComments.Add(new SupportTicketComment
                    {
                        SupportTicketId = ticketA,
                        AuthorUserId = b.Developer.UserID,
                        Text = "Invalid database reference"
                    });
                    var fk = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
                    Assert.Equal(1452, Assert.IsType<MySqlException>(fk.InnerException).Number);
                    db.ChangeTracker.Clear();
                    db.SalarySlips.Add(Slip(b.Manager.UserID, b.Structure.EmployeeSalaryStructureId, 2));
                    fk = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
                    Assert.Equal(1452, Assert.IsType<MySqlException>(fk.InnerException).Number);
                }

                await unscoped.Companies.Where(row => row.CompanyId == companyA.CompanyId).ExecuteUpdateAsync(update => update
                    .SetProperty(row => row.IsActive, false).SetProperty(row => row.AuthVersion, row => row.AuthVersion + 1), ct);
                await Request(http, HttpMethod.Get, "/api/Dashboard/Get-Dashboard", HttpStatusCode.Unauthorized, ct, bearer: admin);
                await Request(http, HttpMethod.Get, "/api/Dashboard/Get-Dashboard", HttpStatusCode.OK, ct, bearer: foreignAdmin);

                await using var tenantA = new MySqlDbContext(options, new Tenant(companyA.CompanyId));
                Assert.Equal(companyA.CompanyId, await tenantA.Users.Where(user => user.Email == "added@example.test")
                    .Select(user => user.CompanyId).SingleAsync(ct));
                await using var tenantB = new MySqlDbContext(options, new Tenant(companyB.CompanyId));
                Assert.Equal("Pending", await tenantB.LeaveRequests.Select(leave => leave.Status).SingleAsync(ct));
                Assert.Equal("Open", await tenantB.SupportTickets.Select(ticket => ticket.Status).SingleAsync(ct));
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
            try { await unscoped.Database.EnsureDeletedAsync(); }
            finally { files.Delete(recursive: true); }
        }
    }

    private static async Task CheckUsersAndWorkAsync(HttpClient http, Fixture a, Fixture b, string admin, string hr,
        string manager, string developer, CancellationToken ct)
    {
        var users = Data(await Request(http, HttpMethod.Get, "/api/RoleManage/Get-AllUser", HttpStatusCode.OK, ct, bearer: hr));
        Assert.Equal(5, users.GetArrayLength());
        Assert.All(users.EnumerateArray(), user => Assert.Contains("@alphatest.example.test", user.GetProperty("email").GetString()));
        await Request(http, HttpMethod.Post, "/api/RoleManage/Role-Assign", HttpStatusCode.NotFound, ct,
            new { userID = b.Developer.UserID, roleID = UserRoles.ManagerId }, admin);
        await Request(http, HttpMethod.Post, "/api/RoleManage/Role-Assign", HttpStatusCode.Forbidden, ct,
            new { userID = a.Hr.UserID, roleID = UserRoles.AdminId }, hr);
        await Request(http, HttpMethod.Post, "/api/Auth/Register", HttpStatusCode.OK, ct,
            new { fullName = "New Developer", email = "added@example.test", phoneNumber = "5555550123",
                password = Password, companyId = b.Company.CompanyId }, hr);
        await Request(http, HttpMethod.Post, "/api/Auth/Register", HttpStatusCode.Forbidden, ct,
            new { fullName = "Denied Developer", email = "denied@example.test", phoneNumber = "5555550124",
                password = Password }, developer);

        await Request(http, HttpMethod.Put, $"/api/Projects/Edit-Project/{b.Project.ProjectId}", HttpStatusCode.NotFound, ct,
            new { projectName = "Changed", description = "Unauthorised edit", status = "Active" }, admin);
        await Request(http, HttpMethod.Post, "/api/Projects/Assign-Developer-To-Project", HttpStatusCode.BadRequest, ct,
            new { projectID = a.Project.ProjectId, developerIDs = new[] { b.Developer.UserID } }, manager);
        await Request(http, HttpMethod.Post, "/api/Task/Assign-Task", HttpStatusCode.BadRequest, ct,
            new { taskID = a.Task.TaskId, developerID = b.Developer.UserID }, manager);
        await Request(http, HttpMethod.Post, "/api/Task/Assign-Task", HttpStatusCode.OK, ct,
            new { taskID = a.Task.TaskId, developerID = a.Developer.UserID }, manager);
        await Request(http, HttpMethod.Get, $"/api/Task/Get-Task-Details/{a.Task.TaskId}", HttpStatusCode.OK, ct, bearer: developer);
        await Request(http, HttpMethod.Get, $"/api/Task/Get-Task-Details/{b.Task.TaskId}", HttpStatusCode.NotFound, ct, bearer: developer);
        await Request(http, HttpMethod.Get, $"/api/github/Repository/{b.Project.ProjectId}", HttpStatusCode.NotFound, ct, bearer: developer);
        await Request(http, HttpMethod.Get, "/api/Dashboard/Get-Dashboard", HttpStatusCode.Unauthorized, ct);
    }

    private static async Task CheckAttendanceAndLeaveAsync(HttpClient http, Fixture a, Fixture b, string hr, string manager,
        string developer, CancellationToken ct)
    {
        var team = Data(await Request(http, HttpMethod.Get, $"/api/Attendance/Get-Team-Attendance?date={AttendanceDate:yyyy-MM-dd}",
            HttpStatusCode.OK, ct, bearer: manager));
        Assert.Equal(a.Developer.UserID, team.EnumerateArray().Single().GetProperty("userID").GetGuid());
        var foreignAttendance = Data(await Request(http, HttpMethod.Get,
            $"/api/Attendance/Get-All-Attendance?date={AttendanceDate:yyyy-MM-dd}&userId={b.Developer.UserID}",
            HttpStatusCode.OK, ct, bearer: hr));
        Assert.Empty(foreignAttendance.EnumerateArray());
        await Request(http, HttpMethod.Get, "/api/Attendance/Get-All-Attendance", HttpStatusCode.Forbidden, ct, bearer: developer);
        var leaveTypes = Data(await Request(http, HttpMethod.Get, "/api/LeaveApplicationContrller/Get-Available-Leave-Types",
            HttpStatusCode.OK, ct, bearer: developer));
        Assert.Single(leaveTypes.EnumerateArray());
        Assert.DoesNotContain("BETATEST", leaveTypes.ToString(), StringComparison.Ordinal);
        await Request(http, HttpMethod.Get, $"/api/LeaveAllocation/Get-Employee-Balance/{b.Developer.UserID}?year=2025",
            HttpStatusCode.NotFound, ct, bearer: hr);
        await Request(http, HttpMethod.Put, $"/api/LeaveApplicationContrller/Approve-And-Reject-Leave/{b.Leave.LeaveRequestId}",
            HttpStatusCode.NotFound, ct, new { status = (int)LeaveStatus.Approved }, manager);
        await Request(http, HttpMethod.Put, $"/api/LeaveApplicationContrller/Approve-And-Reject-Leave/{a.Leave.LeaveRequestId}",
            HttpStatusCode.OK, ct, new { status = (int)LeaveStatus.Approved }, manager);
    }

    private static async Task CheckSalaryAsync(HttpClient http, Fixture a, Fixture b, string hr, string developer,
        string foreignDeveloper, CancellationToken ct)
    {
        await Request(http, HttpMethod.Post, "/api/SalaryManagement/Calculate-Salary", HttpStatusCode.NotFound, ct,
            new { userId = b.Developer.UserID, month = 1, year = 2025 }, hr);
        var generated = Data(await Request(http, HttpMethod.Post, "/api/SalaryManagement/Generate-Salary-Slip",
            HttpStatusCode.OK, ct, new { userId = a.Developer.UserID, month = 1, year = 2025 }, hr));
        var id = generated.GetProperty("salarySlipId").GetGuid();
        var detail = Data(await Request(http, HttpMethod.Get, $"/api/SalaryManagement/Get-Salary-Slip/{id}",
            HttpStatusCode.OK, ct, bearer: hr));
        Assert.Equal(a.Company.CompanyName, detail.GetProperty("companyName").GetString());
        await Request(http, HttpMethod.Get, $"/api/SalaryManagement/Get-Salary-Slip/{b.SalarySlip.SalarySlipId}",
            HttpStatusCode.NotFound, ct, bearer: hr);
        var mine = Data(await Request(http, HttpMethod.Get, "/api/SalaryManagement/Get-My-Salary-Slips",
            HttpStatusCode.OK, ct, bearer: developer));
        Assert.Equal(id, mine.EnumerateArray().Single().GetProperty("salarySlipId").GetGuid());
        await Request(http, HttpMethod.Get, $"/api/SalaryManagement/Download-Salary-Slip/{id}", HttpStatusCode.NotFound, ct, bearer: foreignDeveloper);
        await Request(http, HttpMethod.Get, $"/api/SalaryManagement/Download-Salary-Slip/{a.SalarySlip.SalarySlipId}",
            HttpStatusCode.NotFound, ct, bearer: developer);
        using var pdfResponse = await GetAsset(http, $"/api/SalaryManagement/Download-Salary-Slip/{id}", developer, ct);
        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
        Assert.True(pdfResponse.Headers.CacheControl?.NoStore);
        using var pdf = PdfDocument.Open(await pdfResponse.Content.ReadAsByteArrayAsync(ct));
        Assert.Contains("Alpha", pdf.GetPage(1).Text);
        Assert.DoesNotContain("Beta", pdf.GetPage(1).Text);
    }

    private static async Task<Guid> CheckSupportAsync(HttpClient http, Fixture a, Fixture b, string admin, string hr,
        string developer, string otherDeveloper, string foreignDeveloper, string foreignManager, string foreignHr, CancellationToken ct)
    {
        var ticketA = Data(await Request(http, HttpMethod.Post, "/api/SupportTicket/Create-Ticket", HttpStatusCode.OK, ct,
            new { issueType = "SystemIssue", description = "Alpha needs support", companyId = b.Company.CompanyId }, developer))
            .GetProperty("ticketId").GetGuid();
        var ticketB = Data(await Request(http, HttpMethod.Post, "/api/SupportTicket/Create-Ticket", HttpStatusCode.OK, ct,
            new { issueType = "SystemIssue", description = "Beta needs support", companyId = a.Company.CompanyId }, foreignDeveloper))
            .GetProperty("ticketId").GetGuid();
        foreach (var viewer in new[] { admin, hr })
        {
            var inbox = Data(await Request(http, HttpMethod.Get, "/api/SupportTicket/Inbox", HttpStatusCode.OK, ct, bearer: viewer));
            Assert.Equal(ticketA, inbox.EnumerateArray().Single().GetProperty("ticketId").GetGuid());
        }
        await Request(http, HttpMethod.Put, $"/api/SupportTicket/Close-Ticket/{ticketA}", HttpStatusCode.NotFound, ct, bearer: foreignHr);
        await Request(http, HttpMethod.Post, $"/api/SupportTicket/{ticketB}/Comments", HttpStatusCode.NotFound, ct,
            new { text = "Invalid response" }, developer);
        await Request(http, HttpMethod.Post, $"/api/SupportTicket/{ticketA}/Comments", HttpStatusCode.Forbidden, ct,
            new { text = "Unassigned employee" }, otherDeveloper);
        var comment = Data(await Request(http, HttpMethod.Post, $"/api/SupportTicket/{ticketA}/Comments", HttpStatusCode.Created, ct,
            new { text = "Requester update", companyId = b.Company.CompanyId, authorUserId = b.Developer.UserID }, developer));
        Assert.Equal(a.Developer.UserID, comment.GetProperty("authorUserId").GetGuid());
        var comments = Data(await Request(http, HttpMethod.Get, $"/api/SupportTicket/{ticketA}/Comments", HttpStatusCode.OK, ct, bearer: hr));
        Assert.Equal("Requester update", comments.EnumerateArray().Single().GetProperty("text").GetString());
        await Request(http, HttpMethod.Get, $"/api/SupportTicket/{ticketA}/Comments", HttpStatusCode.NotFound, ct, bearer: foreignManager);
        return ticketA;
    }

    private static async Task CheckPhotosAsync(HttpClient http, Fixture a, Fixture b, string developer, string foreignDeveloper,
        string legacyUrl, byte[] png, DirectoryInfo privateImages, CancellationToken ct)
    {
        using (var legacy = await GetAsset(http, legacyUrl, developer, ct))
            Assert.Equal(HttpStatusCode.OK, legacy.StatusCode);
        using (var legacy = await GetAsset(http, legacyUrl, null, ct))
            Assert.Equal(HttpStatusCode.Unauthorized, legacy.StatusCode);
        using var upload = new HttpRequestMessage(HttpMethod.Put, "/api/Auth/Update-Profile-Image");
        upload.Headers.Authorization = new AuthenticationHeaderValue("Bearer", developer);
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(png), "image", "photo.png");
        upload.Content = form;
        using var uploadResponse = await http.SendAsync(upload, ct);
        Assert.Equal(HttpStatusCode.OK, uploadResponse.StatusCode);
        var body = await uploadResponse.Content.ReadFromJsonAsync<JsonElement>(ct);
        var path = Data(body).GetProperty("profileImage").GetString()!;
        Assert.StartsWith($"/profile-images/{a.Company.CompanyId:D}/", path);
        Assert.True(File.Exists(Path.Combine(privateImages.FullName, a.Company.CompanyId.ToString("D"), Path.GetFileName(path))));
        using (var anonymous = await GetAsset(http, path, null, ct))
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using (var crossCompany = await GetAsset(http, path, foreignDeveloper, ct))
            Assert.Equal(HttpStatusCode.NotFound, crossCompany.StatusCode);
        var apiPath = path.Replace("/profile-images/", "/api/Auth/Profile-Image/", StringComparison.Ordinal);
        using (var wrongCompanyPath = await GetAsset(http, apiPath.Replace(a.Company.CompanyId.ToString("D"), b.Company.CompanyId.ToString("D"),
                   StringComparison.Ordinal), developer, ct))
            Assert.Equal(HttpStatusCode.NotFound, wrongCompanyPath.StatusCode);
        using var image = await GetAsset(http, apiPath, developer, ct);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.True(image.Headers.CacheControl?.NoStore);
        Assert.Equal(png, await image.Content.ReadAsByteArrayAsync(ct));
    }

    private static async Task CheckDashboardAsync(HttpClient http, string admin, string hr, string manager, string developer,
        string foreignAdmin, CancellationToken ct)
    {
        async Task<JsonElement> GetDashboard(string token) => Data(await Request(http, HttpMethod.Get, "/api/Dashboard/Get-Dashboard",
            HttpStatusCode.OK, ct, bearer: token));
        var overview = await GetDashboard(admin);
        Assert.Equal(6, overview.GetProperty("totalEmployees").GetInt32());
        foreach (var count in new[] { "totalProjects", "totalTasks", "totalAttendanceRecords", "totalLeaveRequests", "totalSupportTickets" })
            Assert.Equal(1, overview.GetProperty(count).GetInt32());
        Assert.Equal(4, (await GetDashboard(foreignAdmin)).GetProperty("totalEmployees").GetInt32());
        Assert.Equal(2, (await GetDashboard(manager)).GetProperty("totalEmployees").GetInt32());
        Assert.Equal(1, (await GetDashboard(developer)).GetProperty("totalEmployees").GetInt32());
        Assert.Equal(1, (await GetDashboard(hr)).GetProperty("totalLeaveRequests").GetInt32());
    }

    private static async Task<Fixture> SeedAsync(DbContextOptions<MySqlDbContext> options, Companies company, bool extraDeveloper,
        CancellationToken ct)
    {
        await using var db = new MySqlDbContext(options, new Tenant(company.CompanyId));
        User NewEmployee(UserRole role, string name, Guid? managerId = null)
        {
            var user = new User { UserID = Guid.CreateVersion7(), CompanyId = company.CompanyId, RoleId = role.ToId(),
                FullName = $"{company.CompanyCode} {name}", Email = $"{name}@{company.CompanyCode.ToLowerInvariant()}.example.test",
                ManagerId = managerId };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
            return user;
        }
        var admin = NewEmployee(UserRole.Admin, "admin");
        var hr = NewEmployee(UserRole.Hr, "hr", admin.UserID);
        var manager = NewEmployee(UserRole.Manager, "manager");
        var developer = NewEmployee(UserRole.Developer, "developer", manager.UserID);
        var other = extraDeveloper ? NewEmployee(UserRole.Developer, "unassigned") : null;
        db.Users.AddRange(admin, hr, manager, developer);
        if (other is not null) db.Users.Add(other);
        await db.SaveChangesAsync(ct);
        var project = new Projects { ProjectId = Guid.CreateVersion7(), ProjectName = $"{company.CompanyCode} Project",
            CreatedByUserId = manager.UserID, AssignedToUserId = manager.UserID };
        var task = new Tasks { TaskId = Guid.CreateVersion7(), ProjectId = project.ProjectId, CreatedByUserId = manager.UserID, Title = "Fix test task" };
        var leaveType = new LeaveTypes { LeaveTypeId = Guid.CreateVersion7(), Name = $"{company.CompanyCode} Paid Leave", AnnualQuota = 10, IsPaid = true };
        var leave = new LeaveRequests { LeaveRequestId = Guid.CreateVersion7(), LeaveTypeId = leaveType.LeaveTypeId,
            UserId = developer.UserID, StartDate = AttendanceDate.AddDays(1), EndDate = AttendanceDate.AddDays(1),
            Reason = "Scheduled leave", TotalDays = 1 };
        var structure = new EmployeeSalaryStructures { EmployeeSalaryStructureId = Guid.CreateVersion7(),
            UserId = developer.UserID, BasicSalary = 30000, EffectiveFrom = new DateOnly(2024, 12, 1) };
        var slip = Slip(developer.UserID, structure.EmployeeSalaryStructureId, 12);
        slip.Status = extraDeveloper ? "Draft" : SalarySlips.StatusBySalary;
        db.AddRange(project, task, new ProjectMember { ProjectId = project.ProjectId, UserId = developer.UserID },
            leaveType, leave, new EmployeeLeaveBalances { UserId = developer.UserID, LeaveTypeId = leaveType.LeaveTypeId,
                Year = 2025, AllocatedDays = 10 }, structure, slip,
            new Attendance { UserId = developer.UserID, AttendanceDate = AttendanceDate,
                CheckInTime = AttendanceDate.ToDateTime(new TimeOnly(4, 0), DateTimeKind.Utc),
                CheckOutTime = AttendanceDate.ToDateTime(new TimeOnly(13, 0), DateTimeKind.Utc), WorkingMinutes = 540 });
        await db.SaveChangesAsync(ct);
        return new(company, admin, hr, manager, developer, other, project, task, leave, structure, slip);
    }

    private static SalarySlips Slip(Guid userId, Guid structureId, int month) => new()
    {
        SalarySlipId = Guid.CreateVersion7(), UserId = userId, EmployeeSalaryStructureId = structureId,
        Month = month, Year = 2024, GrossSalary = 30000, NetSalary = 30000, PublishedAt = DateTime.UtcNow
    };

    private static async Task<string> Login(HttpClient http, Fixture fixture, User user, CancellationToken ct)
    {
        var response = await Request(http, HttpMethod.Post, "/api/Auth/Login", HttpStatusCode.OK, ct,
            new { companyCode = fixture.Company.CompanyCode, user.Email, password = Password });
        return Data(response).GetProperty("token").GetString()!;
    }

    private static async Task<HttpResponseMessage> GetAsset(HttpClient http, string path, string? bearer, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (bearer is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return await http.SendAsync(request, ct);
    }

    private static JsonElement Data(JsonElement response) => response.GetProperty("data");

    private static Task<JsonElement> Request(HttpClient http, HttpMethod method, string path, HttpStatusCode status,
        CancellationToken ct, object? body = null, string? bearer = null) =>
        SaasLifecycleTests.SendAsync(http, method, path, status, ct, body, bearer);

    private sealed record Tenant(Guid? CompanyId) : ICurrentTenant;
    private sealed record Fixture(Companies Company, User Admin, User Hr, User Manager, User Developer, User? OtherDeveloper,
        Projects Project, Tasks Task, LeaveRequests Leave, EmployeeSalaryStructures Structure, SalarySlips SalarySlip);

    private sealed class PublicGitHubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/users/example-user")
            {
                Assert.Equal("profile-only-fixture", request.Headers.Authorization?.Parameter);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { id = 1, login = "example-user" })
                });
            }

            Assert.Equal("/users/example-user/repos", request.RequestUri.AbsolutePath);
            Assert.Null(request.Headers.Authorization);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new[]
                {
                    new { name = "public-repo", visibility = "public", @private = false },
                    new { name = "private-repo", visibility = "private", @private = true },
                    new { name = "internal-repo", visibility = "internal", @private = false }
                })
            });
        }
    }
}
