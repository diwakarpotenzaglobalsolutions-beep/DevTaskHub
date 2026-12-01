using System.Linq.Expressions;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using MySql.EntityFrameworkCore.Extensions;

namespace DevTaskHubBackend.Data;

public class MySqlDbContext : MyDbContext
{
    internal const string TenantFilter = "Tenant";
    internal const string SoftDeleteFilter = "SoftDelete";
    private static readonly Guid LegacyCompanyId = new("01a22b59-a1ab-79a9-8169-b1dc851fe1a6");

    private readonly DbContextOptions<MySqlDbContext> _options;
    private readonly ICurrentTenant? _tenant;

    public MySqlDbContext(DbContextOptions<MySqlDbContext> options, ICurrentTenant? tenant = null) : base(options)
    {
        _options = options;
        _tenant = tenant;
    }

    private Guid? TenantCompanyId => _tenant?.CompanyId;

    // Credential endpoints use this scope after identifying a company and proving a password, challenge, or refresh token.
    internal MySqlDbContext ForCredentialLifecycle(Guid companyId) => new(_options, new VerifiedTenant(companyId));

    internal async Task InsertCompanyAndFirstAdminAsync(Companies company, User admin, CancellationToken cancellationToken)
    {
        if (company.CompanyId == Guid.Empty || admin.CompanyId != company.CompanyId ||
            admin.RoleId != UserRoles.AdminId || company.EmailVerifiedAt is not null)
            throw new InvalidOperationException("Invalid initial company provisioning state.");

        await Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
        {
            await using var writer = new MySqlDbContext(_options, new VerifiedTenant(company.CompanyId));
            // A retry after an ambiguous commit uses the same application-generated ID.
            if (await writer.Companies.AnyAsync(row => row.CompanyId == company.CompanyId, ct))
                return;

            await using var transaction = await writer.Database.BeginTransactionAsync(ct);
            writer.Companies.Add(company);
            writer.Users.Add(admin);
            writer.LeaveTypes.AddRange(
                DefaultLeave("Casual", "Paid casual leave", 12, true),
                DefaultLeave("Emergency", "Paid emergency leave", 5, true),
                DefaultLeave("Vacation", "Paid vacation leave", 15, true),
                DefaultLeave("Unpaid", "Unpaid leave", 0, false));
            await writer.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }, cancellationToken);
    }

    private static LeaveTypes DefaultLeave(string name, string description, decimal quota, bool isPaid) => new()
    {
        LeaveTypeId = Guid.CreateVersion7(),
        Name = name,
        Description = description,
        AnnualQuota = quota,
        IsPaid = isPaid,
        AllowHalfDay = isPaid,
        IsActive = true,
        CreatedAt = DateTime.UtcNow
    };

    private sealed record VerifiedTenant(Guid TenantId) : ICurrentTenant
    {
        public Guid? CompanyId => TenantId == Guid.Empty ? null : TenantId;
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateTenantWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateTenantWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateTenantWrites()
    {
        var companyId = TenantCompanyId;
        var entries = ChangeTracker.Entries<ICompanyScoped>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();
        if (entries.Length == 0)
            return;
        if (companyId is null || companyId == Guid.Empty)
            throw new AppException(StatusCodes.Status403Forbidden, "A valid company is required.");

        foreach (var entry in entries)
        {
            var ownership = entry.Property(row => row.CompanyId);
            if (entry.State == EntityState.Added && ownership.CurrentValue == Guid.Empty)
                continue;

            if (ownership.CurrentValue != companyId ||
                (entry.State != EntityState.Added && ownership.OriginalValue != companyId))
                throw new AppException(StatusCodes.Status403Forbidden, "The record belongs to a different company.");

            if (entry.State == EntityState.Modified)
                ownership.IsModified = false;
        }

        // Stamp the whole added graph before EF fixes up composite relationships.
        foreach (var entry in entries.Where(entry => entry.State == EntityState.Added))
            entry.Entity.CompanyId = companyId.Value;
        ChangeTracker.DetectChanges();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Ignore<BaseEntity>();
        ConfigureRoles(modelBuilder);
        ConfigureUsers(modelBuilder);
        ConfigureCompanies(modelBuilder);
        ConfigurePlatformAdmins(modelBuilder);
        ConfigureSystemAdminProfiles(modelBuilder);
        ConfigureSystemSettings(modelBuilder);
        ConfigureSubscriptionPlans(modelBuilder);
        ConfigureSubscriptions(modelBuilder);
        ConfigureProjects(modelBuilder);
        ConfigureTasks(modelBuilder);
        ConfigureProjectMembers(modelBuilder);
        ConfigureTaskComments(modelBuilder);
        ConfigureActivityLogs(modelBuilder);
        ConfigureAttendances(modelBuilder);
        ConfigureLeaveTypes(modelBuilder);
        ConfigureEmployeeLeaveBalances(modelBuilder);
        ConfigureLeaveRequests(modelBuilder);
        ConfigureEmployeeSalaryStructures(modelBuilder);
        ConfigureSalarySlips(modelBuilder);
        ConfigureSalarySlipItems(modelBuilder);
        ConfigureSupportTickets(modelBuilder);
        ConfigureCompanyOwnership(modelBuilder);
        ConfigureAuditColumns(modelBuilder);
        UseUuid7Keys(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    private static void ConfigureRoles(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Role>();
        entity.Property(role => role.RoleName).HasMaxLength(50).IsRequired();
        entity.HasIndex(role => role.RoleName)
            .IsUnique()
            .HasDatabaseName("UX_Roles_RoleName");
        entity.ToTable(table => table.HasCheckConstraint(
            "CK_Roles_RoleName",
            OneOf(nameof(Role.RoleName), UserRoles.All)));
        entity.HasData(
            new { RoleId = UserRole.Admin.ToId(), RoleName = UserRole.Admin.ToName() },
            new { RoleId = UserRole.Manager.ToId(), RoleName = UserRole.Manager.ToName() },
            new { RoleId = UserRole.Developer.ToId(), RoleName = UserRole.Developer.ToName() },
            new { RoleId = UserRole.Hr.ToId(), RoleName = UserRole.Hr.ToName() });
    }

    private static void ConfigureUsers(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<User>();
        entity.HasQueryFilter(SoftDeleteFilter, user => !user.IsDeleted);
        entity.Property(user => user.FullName).HasMaxLength(120).IsRequired();
        entity.Property(user => user.Email)
            .HasMaxLength(254)
            .IsRequired()
            .ForMySQLHasCollation("utf8mb4_unicode_ci");
        entity.Property(user => user.PhoneNumber).HasMaxLength(32);
        entity.Property(user => user.ProfileImage).HasMaxLength(500).IsRequired(false);
        entity.Property(user => user.TotpSecret).HasMaxLength(128);
        entity.Property(user => user.TotpEnabled).HasDefaultValue(false);
        entity.Property(user => user.LoginChallengeHash).HasMaxLength(64);
        entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
        entity.Property(user => user.GitHubUserName).HasMaxLength(39);
        entity.Property(user => user.GitHubProfileUrl).HasMaxLength(200);
        entity.Property(user => user.GitHubAvatarUrl).HasMaxLength(500);
        entity.Property(user => user.IsActive).HasDefaultValue(true);
        entity.Property(user => user.IsDeleted).HasDefaultValue(false);
        entity.Property(user => user.RowVersion).IsConcurrencyToken().HasDefaultValue(0u);

        entity.HasIndex(user => user.Email).IsUnique().HasDatabaseName("UX_Users_Email");
        entity.HasIndex(user => new { user.CompanyId, user.PhoneNumber }).IsUnique().HasDatabaseName("UX_Users_PhoneNumber");
        entity.HasIndex(user => new { user.CompanyId, user.GitHubUserName }).IsUnique().HasDatabaseName("UX_Users_GitHubUserName");
        entity.HasIndex(user => new { user.CompanyId, user.GitHubId }).IsUnique().HasDatabaseName("UX_Users_GitHubId");
        entity.HasIndex(user => new { user.RoleId, user.IsActive, user.IsDeleted }).HasDatabaseName("IX_Users_Role_Active");
        entity.HasIndex(user => user.ManagerId).HasDatabaseName("IX_Users_ManagerId");
        entity.HasIndex(user => new { user.IsActive, user.IsDeleted, user.CreatedAt }).HasDatabaseName("IX_Users_Active_CreatedAt");

        entity.ToTable(table => table.HasCheckConstraint(
            "CK_Users_ManagerNotSelf",
            "`ManagerId` IS NULL OR `ManagerId` <> `UserID`"));

        entity.HasOne<Role>().WithMany().HasForeignKey(user => user.RoleId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(user => new { user.CompanyId, user.ManagerId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCompanies(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Companies>();
        entity.HasKey(company => company.CompanyId);
        // The entity initializes this key. An EF generator would also propagate generated
        // values into empty dependent CompanyId foreign keys while tracking additions.
        entity.Property(company => company.CompanyId)
            .ForMySQLHasCollation("utf8mb4_unicode_ci")
            .ValueGeneratedNever();
        entity.Property(company => company.CompanyName).HasMaxLength(150).IsRequired();
        entity.Property(company => company.CompanyCode).HasMaxLength(50).IsRequired()
            .ForMySQLHasCollation("utf8mb4_unicode_ci");
        entity.Property(company => company.Email).HasMaxLength(254).IsRequired();
        entity.Property(company => company.PhoneNumber).HasMaxLength(32);
        entity.Property(company => company.PrimaryColor).HasMaxLength(7).IsRequired();
        entity.Property(company => company.SecondaryColor).HasMaxLength(7).IsRequired();
        entity.Property(company => company.LogoContent).HasColumnType("longblob");
        entity.Property(company => company.LogoContentType).HasMaxLength(20);
        entity.Property(company => company.VerificationTokenHash).HasMaxLength(64);
        entity.Property(company => company.IsActive).HasDefaultValue(true);
        entity.Property(company => company.CreatedAt).HasColumnType("datetime(6)")
            .HasDefaultValueSql("(UTC_TIMESTAMP(6))");
        entity.Property(company => company.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(company => company.CompanyCode).IsUnique().HasDatabaseName("UX_Companies_CompanyCode");
        entity.HasData(new
        {
            CompanyId = LegacyCompanyId,
            CompanyName = "Legacy Company",
            CompanyCode = "LEGACY-01A22B59-A1AB-79A9-8169-B1DC851FE1A6",
            Email = "legacy-company@example.invalid",
            PrimaryColor = "#0F766E",
            SecondaryColor = "#FB7185",
            IsActive = true,
            CreatedAt = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc),
            EmailVerifiedAt = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc),
            AuthVersion = 0L
        });
    }

    private static void ConfigurePlatformAdmins(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<PlatformAdmins>();
        entity.HasKey(admin => admin.PlatformAdminId);
        entity.Property(admin => admin.FullName).HasMaxLength(120).IsRequired();
        entity.Property(admin => admin.Email).HasMaxLength(254).IsRequired()
            .ForMySQLHasCollation("utf8mb4_unicode_ci");
        entity.Property(admin => admin.PasswordHash).HasMaxLength(500).IsRequired();
        entity.Property(admin => admin.TotpSecretProtected).HasMaxLength(512);
        entity.Property(admin => admin.IsActive).HasDefaultValue(true);
        entity.Property(admin => admin.CreatedAt).HasColumnType("datetime(6)")
            .HasDefaultValueSql("(UTC_TIMESTAMP(6))");
        entity.Property(admin => admin.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(admin => admin.Email).IsUnique().HasDatabaseName("UX_PlatformAdmins_Email");
    }

    private static void ConfigureSystemAdminProfiles(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SystemAdminProfile>();
        entity.HasKey(profile => profile.SystemAdminProfileId);
        entity.Property(profile => profile.PhoneNumber).HasMaxLength(32);
        entity.Property(profile => profile.Designation).HasMaxLength(80);
        entity.Property(profile => profile.Address).HasMaxLength(250);
        entity.Property(profile => profile.CreatedAt).HasColumnType("datetime(6)")
            .HasDefaultValueSql("(UTC_TIMESTAMP(6))");
        entity.Property(profile => profile.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(profile => profile.PlatformAdminId).IsUnique().HasDatabaseName("UX_SystemAdminProfiles_PlatformAdminId");
        entity.HasOne<PlatformAdmins>().WithMany().HasForeignKey(profile => profile.PlatformAdminId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureSystemSettings(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SystemSetting>();
        entity.HasKey(setting => setting.SystemSettingId);
        entity.Property(setting => setting.PlatformName).HasMaxLength(120).IsRequired();
        entity.Property(setting => setting.SupportEmail).HasMaxLength(254).IsRequired();
        entity.Property(setting => setting.SupportPhone).HasMaxLength(32);
        entity.Property(setting => setting.Currency).HasMaxLength(3).IsRequired();
        entity.Property(setting => setting.CreatedAt).HasColumnType("datetime(6)")
            .HasDefaultValueSql("(UTC_TIMESTAMP(6))");
        entity.Property(setting => setting.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasOne<PlatformAdmins>().WithMany().HasForeignKey(setting => setting.UpdatedByPlatformAdminId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasData(new
        {
            SystemSettingId = SystemSetting.DefaultId,
            PlatformName = "DevTaskHub",
            SupportEmail = "support@devtaskhub.example",
            Currency = "INR",
            TrialDays = 14,
            CreatedAt = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc)
        });
    }

    private static void ConfigureSubscriptionPlans(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SubscriptionPlan>();
        entity.HasKey(plan => plan.SubscriptionPlanId);
        entity.Property(plan => plan.PlanName).HasMaxLength(50).IsRequired();
        entity.Property(plan => plan.Amount).HasPrecision(12, 2);
        entity.Property(plan => plan.IsActive).HasDefaultValue(true);
        entity.Property(plan => plan.CreatedAt).HasColumnType("datetime(6)")
            .HasDefaultValueSql("(UTC_TIMESTAMP(6))");
        entity.Property(plan => plan.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(plan => plan.PlanName).IsUnique().HasDatabaseName("UX_SubscriptionPlans_PlanName");
        entity.HasOne<PlatformAdmins>().WithMany().HasForeignKey(plan => plan.CreatedByPlatformAdminId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.ToTable(table => table.HasCheckConstraint(
            "CK_SubscriptionPlans_DurationMonths",
            OneOf(nameof(SubscriptionPlan.DurationMonths), SubscriptionPlan.Durations.Select(month => month.ToString()))));
    }

    private static void ConfigureSubscriptions(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Subscription>();
        entity.HasKey(subscription => subscription.SubscriptionId);
        entity.Property(subscription => subscription.CompanyId).ForMySQLHasCollation("utf8mb4_unicode_ci");
        entity.Property(subscription => subscription.PlanName).HasMaxLength(50).IsRequired();
        entity.Property(subscription => subscription.Amount).HasPrecision(12, 2);
        entity.Property(subscription => subscription.StartsOn).HasConversion<DateOnlyConverter>().HasColumnType("date");
        entity.Property(subscription => subscription.EndsOn).HasConversion<DateOnlyConverter>().HasColumnType("date");
        entity.Property(subscription => subscription.Status).HasMaxLength(20).IsRequired();
        entity.Property(subscription => subscription.Notes).HasMaxLength(500);
        entity.Property(subscription => subscription.CreatedAt).HasColumnType("datetime(6)")
            .HasDefaultValueSql("(UTC_TIMESTAMP(6))");
        entity.Property(subscription => subscription.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(subscription => new { subscription.CompanyId, subscription.Status })
            .HasDatabaseName("IX_Subscriptions_Company_Status");
        entity.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(subscription => subscription.SubscriptionPlanId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Companies>().WithMany().HasForeignKey(subscription => subscription.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<PlatformAdmins>().WithMany().HasForeignKey(subscription => subscription.CreatedByPlatformAdminId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.ToTable(table => table.HasCheckConstraint(
            "CK_Subscriptions_Status",
            OneOf(nameof(Subscription.Status), Subscription.Statuses)));
    }

    private static void ConfigureProjects(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Projects>();
        entity.HasQueryFilter(SoftDeleteFilter, project => !project.IsDeleted);
        entity.Property(project => project.ProjectName).HasMaxLength(150).IsRequired();
        entity.Property(project => project.Description).HasMaxLength(4000).IsRequired().HasDefaultValue(string.Empty);
        entity.Property(project => project.Status).HasMaxLength(20).IsRequired().HasDefaultValue(nameof(ProjectStatus.Active));
        entity.Property(project => project.GitHubOwner).HasMaxLength(39);
        entity.Property(project => project.GitHubRepoName).HasMaxLength(100);
        entity.Property(project => project.IsDeleted).HasDefaultValue(false);
        entity.Property(project => project.RowVersion).IsConcurrencyToken().HasDefaultValue(0u);

        entity.HasIndex(project => new { project.CreatedByUserId, project.IsDeleted, project.Status }).HasDatabaseName("IX_Projects_Owner_Status");
        entity.HasIndex(project => new { project.IsDeleted, project.Status, project.CreatedAt }).HasDatabaseName("IX_Projects_Status_CreatedAt");
        entity.HasIndex(project => new { project.CompanyId, project.GitHubOwner, project.GitHubRepoName }).IsUnique().HasDatabaseName("UX_Projects_GitHubRepo");

        var projectStatus = entity.Property(project => project.Status).Metadata.Name;
        entity.ToTable(table => table.HasCheckConstraint(
            "CK_Projects_Status",
            OneOf(projectStatus, Enum.GetNames<ProjectStatus>())));

        entity.HasOne<User>().WithMany().HasForeignKey(project => new { project.CompanyId, project.CreatedByUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(project => new { project.CompanyId, project.AssignedToUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureTasks(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Tasks>();
        entity.HasQueryFilter(SoftDeleteFilter, task => !task.IsDeleted);
        entity.Property(task => task.Title).HasMaxLength(200).IsRequired();
        entity.Property(task => task.TaskSummery).HasMaxLength(4000);
        entity.Property(task => task.Comment).HasMaxLength(2000);
        entity.Property(task => task.Status).HasMaxLength(20).IsRequired().HasDefaultValue(nameof(TaskStatus.ToDo));
        entity.Property(task => task.Priority).HasMaxLength(20).IsRequired().HasDefaultValue(nameof(TaskPriority.Medium));
        entity.Property(task => task.GitHubPRStatus).HasMaxLength(20);
        entity.Property(task => task.GitHubPRUrl).HasMaxLength(500);
        entity.Property(task => task.IsDeleted).HasDefaultValue(false);
        entity.Property(task => task.DueDate).HasColumnType("datetime(6)");
        entity.Property(task => task.LastSyncedAt).HasColumnType("datetime(6)");
        entity.Property(task => task.RowVersion).IsConcurrencyToken().HasDefaultValue(0u);

        entity.HasIndex(task => new { task.ProjectId, task.IsDeleted, task.Status, task.DueDate }).HasDatabaseName("IX_Tasks_Project_Board");
        entity.HasIndex(task => new { task.AssignedToUserId, task.IsDeleted, task.Status, task.DueDate }).HasDatabaseName("IX_Tasks_Assignee_Board");
        entity.HasIndex(task => new { task.ProjectId, task.CreatedAt }).HasDatabaseName("IX_Tasks_Project_Created");
        entity.HasIndex(task => new { task.CompanyId, task.ProjectId, task.GitHubPRNumber }).IsUnique().HasDatabaseName("UX_Tasks_Project_PullRequest");

        var taskStatus = entity.Property(task => task.Status).Metadata.Name;
        var taskPriority = entity.Property(task => task.Priority).Metadata.Name;
        var pullRequestStatus = entity.Property(task => task.GitHubPRStatus).Metadata.Name;
        entity.ToTable(table =>
        {
            table.HasCheckConstraint("CK_Tasks_Status", OneOf(taskStatus, Enum.GetNames<TaskStatus>()));
            table.HasCheckConstraint("CK_Tasks_Priority", OneOf(taskPriority, Enum.GetNames<TaskPriority>()));
            table.HasCheckConstraint("CK_Tasks_GitHubPRStatus", OneOf(pullRequestStatus, Enum.GetNames<PullRequestStatus>(), allowNull: true));
        });

        entity.HasOne<Projects>().WithMany().HasForeignKey(task => new { task.CompanyId, task.ProjectId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.ProjectId })
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(task => new { task.CompanyId, task.AssignedToUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(task => new { task.CompanyId, task.CreatedByUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureProjectMembers(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ProjectMember>();
        entity.HasIndex(member => new { member.CompanyId, member.ProjectId, member.UserId }).IsUnique().HasDatabaseName("UX_ProjectMembers_Project_User");
        entity.HasIndex(member => new { member.UserId, member.ProjectId }).HasDatabaseName("IX_ProjectMembers_User_Project");
        entity.HasOne<Projects>().WithMany().HasForeignKey(member => new { member.CompanyId, member.ProjectId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.ProjectId })
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(member => new { member.CompanyId, member.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureTaskComments(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<TaskComment>();
        entity.HasQueryFilter(SoftDeleteFilter, comment => !comment.IsDeleted);
        entity.Property(comment => comment.Comment).HasMaxLength(2000).IsRequired();
        entity.Property(comment => comment.IsDeleted).HasDefaultValue(false);
        entity.HasIndex(comment => new { comment.TaskId, comment.CreatedAt }).HasDatabaseName("IX_TaskComments_Task_Created");
        entity.HasIndex(comment => comment.UserId).HasDatabaseName("IX_TaskComments_User");
        entity.HasOne<Tasks>().WithMany().HasForeignKey(comment => new { comment.CompanyId, comment.TaskId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.TaskId })
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<User>().WithMany().HasForeignKey(comment => new { comment.CompanyId, comment.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureActivityLogs(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ActivityLog>();
        entity.Property(log => log.ProjectName).HasMaxLength(150).IsRequired();
        entity.Property(log => log.TaskTitle).HasMaxLength(200);
        entity.Property(log => log.UserName).HasMaxLength(120).IsRequired();
        entity.Property(log => log.Action).HasMaxLength(40).IsRequired();
        entity.Property(log => log.Message).HasMaxLength(500).IsRequired();
        entity.HasIndex(log => new { log.ProjectId, log.CreatedAt }).HasDatabaseName("IX_ActivityLogs_Project_Created");
        entity.HasIndex(log => new { log.UserId, log.CreatedAt }).HasDatabaseName("IX_ActivityLogs_User_Created");
        entity.HasIndex(log => log.TargetUserId).HasDatabaseName("IX_ActivityLogs_TargetUser");
        entity.HasOne<Projects>().WithMany().HasForeignKey(log => new { log.CompanyId, log.ProjectId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.ProjectId })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Tasks>().WithMany().HasForeignKey(log => new { log.CompanyId, log.TaskId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.TaskId })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(log => new { log.CompanyId, log.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<User>().WithMany().HasForeignKey(log => new { log.CompanyId, log.TargetUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureAttendances(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<Attendance>();
        entity.Property(attendance => attendance.AttendanceDate)
            .HasConversion<DateOnlyConverter>()
            .HasColumnType("date");
        entity.Property(attendance => attendance.CheckInTime).HasColumnType("datetime(6)");
        entity.Property(attendance => attendance.CheckOutTime).HasColumnType("datetime(6)");
        entity.Property(attendance => attendance.WorkingMinutes).HasDefaultValue(0);
        entity.Property(attendance => attendance.Status).HasMaxLength(20).IsRequired().HasDefaultValue("Present");
        entity.Property(attendance => attendance.Remarks).HasMaxLength(500);
        entity.Property(attendance => attendance.CreatedAt).HasColumnType("datetime(6)");
        entity.Property(attendance => attendance.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(attendance => new { attendance.CompanyId, attendance.UserId, attendance.AttendanceDate })
            .IsUnique()
            .HasDatabaseName("UX_Attendances_User_Date");
        entity.HasOne<User>().WithMany().HasForeignKey(attendance => new { attendance.CompanyId, attendance.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureLeaveTypes(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<LeaveTypes>();
        entity.HasKey(leaveType => leaveType.LeaveTypeId);
        entity.Property(leaveType => leaveType.AnnualQuota).HasPrecision(10, 2);
        entity.Property(leaveType => leaveType.IsActive).HasDefaultValue(true);
        entity.Property(leaveType => leaveType.CreatedAt).HasColumnType("datetime(6)");
        entity.Property(leaveType => leaveType.UpdatedAt).HasColumnType("datetime(6)");
    }

    private static void ConfigureEmployeeLeaveBalances(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<EmployeeLeaveBalances>();
        entity.HasKey(balance => balance.EmployeeLeaveBalanceId);
        entity.Property(balance => balance.AllocatedDays).HasPrecision(10, 2);
        entity.Property(balance => balance.UsedDays).HasPrecision(10, 2);
        entity.Property(balance => balance.CreatedAt).HasColumnType("datetime(6)");
        entity.Property(balance => balance.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(balance => new { balance.CompanyId, balance.UserId, balance.LeaveTypeId, balance.Year })
            .IsUnique()
            .HasDatabaseName("UX_EmployeeLeaveBalances_User_LeaveType_Year");
        entity.HasOne(balance => balance.User).WithMany().HasForeignKey(balance => new { balance.CompanyId, balance.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(balance => balance.LeaveType).WithMany().HasForeignKey(balance => new { balance.CompanyId, balance.LeaveTypeId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.LeaveTypeId })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureLeaveRequests(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<LeaveRequests>();
        entity.HasKey(request => request.LeaveRequestId);
        entity.Property(request => request.StartDate).HasConversion<DateOnlyConverter>().HasColumnType("date");
        entity.Property(request => request.EndDate).HasConversion<DateOnlyConverter>().HasColumnType("date");
        entity.Property(request => request.TotalDays).HasPrecision(10, 2);
        entity.Property(request => request.Status).HasMaxLength(20).HasDefaultValue("Pending");
        entity.Property(request => request.ReviewedAt).HasColumnType("datetime(6)");
        entity.Property(request => request.CreatedAt).HasColumnType("datetime(6)");
        entity.Property(request => request.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasOne(request => request.User).WithMany().HasForeignKey(request => new { request.CompanyId, request.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(request => request.LeaveType).WithMany().HasForeignKey(request => new { request.CompanyId, request.LeaveTypeId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.LeaveTypeId })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(request => request.ReviewedByUser).WithMany().HasForeignKey(request => new { request.CompanyId, request.ReviewedByUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureEmployeeSalaryStructures(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<EmployeeSalaryStructures>();
        entity.HasKey(structure => structure.EmployeeSalaryStructureId);
        entity.Property(structure => structure.BasicSalary).HasPrecision(18, 2);
        entity.Property(structure => structure.HRA).HasPrecision(18, 2);
        entity.Property(structure => structure.OtherAllowance).HasPrecision(18, 2);
        entity.Property(structure => structure.ProvidentFund).HasPrecision(18, 2);
        entity.Property(structure => structure.ProfessionalTax).HasPrecision(18, 2);
        entity.Property(structure => structure.EffectiveFrom).HasConversion<DateOnlyConverter>().HasColumnType("date");
        entity.Property(structure => structure.IsActive).HasDefaultValue(true).HasSentinel(true);
        entity.Property(structure => structure.CreatedAt).HasColumnType("datetime(6)");
        entity.Property(structure => structure.UpdatedAt).HasColumnType("datetime(6)");
        entity.HasIndex(structure => new { structure.UserId, structure.EffectiveFrom });
        entity.HasOne(structure => structure.User).WithMany().HasForeignKey(structure => new { structure.CompanyId, structure.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureSalarySlips(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SalarySlips>();
        entity.HasKey(slip => slip.SalarySlipId);
        entity.Property(slip => slip.WorkingDays).HasPrecision(10, 2);
        entity.Property(slip => slip.PresentDays).HasPrecision(10, 2);
        entity.Property(slip => slip.PaidLeaveDays).HasPrecision(10, 2);
        entity.Property(slip => slip.UnpaidLeaveDays).HasPrecision(10, 2);
        entity.Property(slip => slip.GrossSalary).HasPrecision(18, 2);
        entity.Property(slip => slip.TotalDeductions).HasPrecision(18, 2);
        entity.Property(slip => slip.NetSalary).HasPrecision(18, 2);
        entity.Property(slip => slip.Status).HasMaxLength(20).HasDefaultValue("Published");
        entity.Property(slip => slip.GeneratedAt).HasColumnType("datetime(6)");
        entity.Property(slip => slip.PublishedAt).HasColumnType("datetime(6)");
        entity.HasIndex(slip => new { slip.CompanyId, slip.UserId, slip.Year, slip.Month })
            .IsUnique()
            .HasDatabaseName("UX_SalarySlips_User_Year_Month");
        entity.ToTable(table => table.HasCheckConstraint("CK_SalarySlips_Month", "`Month` BETWEEN 1 AND 12"));
        entity.HasOne(slip => slip.User).WithMany().HasForeignKey(slip => new { slip.CompanyId, slip.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(slip => slip.EmployeeSalaryStructure).WithMany()
            .HasForeignKey(slip => new { slip.CompanyId, slip.UserId, slip.EmployeeSalaryStructureId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserId, principal.EmployeeSalaryStructureId })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureSalarySlipItems(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<SalarySlipItems>();
        entity.HasKey(item => item.SalarySlipItemId);
        entity.Property(item => item.ItemName).HasMaxLength(120);
        entity.Property(item => item.ItemType).HasMaxLength(30);
        entity.Property(item => item.Amount).HasPrecision(18, 2);
        entity.HasOne(item => item.SalarySlip).WithMany().HasForeignKey(item => new { item.CompanyId, item.SalarySlipId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.SalarySlipId })
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureSupportTickets(ModelBuilder modelBuilder)
    {
        var ticket = modelBuilder.Entity<SupportTicket>();
        ticket.Property(t => t.IssueType).HasMaxLength(30).IsRequired();
        ticket.Property(t => t.Description).HasMaxLength(2000).IsRequired();
        ticket.Property(t => t.Status).HasMaxLength(20).IsRequired().HasDefaultValue(SupportTicketStatuses.Open);
        ticket.ToTable(table =>
        {
            table.HasCheckConstraint("CK_SupportTickets_IssueType", OneOf(nameof(SupportTicket.IssueType), SupportTicketIssueTypes.All));
            table.HasCheckConstraint("CK_SupportTickets_Status", OneOf(nameof(SupportTicket.Status), SupportTicketStatuses.All));
        });
        ticket.HasIndex(t => new { t.RaisedByUserId, t.CreatedAt }).HasDatabaseName("IX_SupportTickets_RaisedBy_Created");
        ticket.HasOne<User>().WithMany().HasForeignKey(t => new { t.CompanyId, t.RaisedByUserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);

        var recipient = modelBuilder.Entity<SupportTicketRecipient>();
        recipient.HasIndex(r => new { r.CompanyId, r.SupportTicketId, r.UserId })
            .IsUnique()
            .HasDatabaseName("UX_SupportTicketRecipients_Ticket_User");
        recipient.HasIndex(r => r.UserId).HasDatabaseName("IX_SupportTicketRecipients_User");
        recipient.HasOne<SupportTicket>().WithMany().HasForeignKey(r => new { r.CompanyId, r.SupportTicketId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.SupportTicketId })
            .OnDelete(DeleteBehavior.Cascade);
        recipient.HasOne<User>().WithMany().HasForeignKey(r => new { r.CompanyId, r.UserId })
            .HasPrincipalKey(principal => new { principal.CompanyId, principal.UserID })
            .OnDelete(DeleteBehavior.Restrict);

        var comment = modelBuilder.Entity<SupportTicketComment>();
        comment.Property(row => row.Text).HasMaxLength(2000).IsRequired();
        comment.HasIndex(row => new { row.CompanyId, row.SupportTicketId, row.CreatedAt });
        comment.HasOne<SupportTicket>().WithMany()
            .HasForeignKey(row => new { row.CompanyId, row.SupportTicketId })
            .HasPrincipalKey(parent => new { parent.CompanyId, parent.SupportTicketId })
            .OnDelete(DeleteBehavior.Cascade);
        comment.HasOne<User>().WithMany()
            .HasForeignKey(row => new { row.CompanyId, row.AuthorUserId })
            .HasPrincipalKey(author => new { author.CompanyId, author.UserID })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private void ConfigureCompanyOwnership(ModelBuilder modelBuilder)
    {
        Expression<Func<Guid?>> currentCompany = () => TenantCompanyId;
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
            .Where(type => typeof(ICompanyScoped).IsAssignableFrom(type.ClrType)))
        {
            var entity = modelBuilder.Entity(entityType.ClrType);
            entity.Property<Guid>(nameof(ICompanyScoped.CompanyId))
                .ForMySQLHasCollation("utf8mb4_unicode_ci")
                .IsRequired()
                .ValueGeneratedNever()
                .IsConcurrencyToken();
            entity.HasIndex(nameof(ICompanyScoped.CompanyId));
            entity.HasOne(typeof(Companies)).WithMany()
                .HasForeignKey(nameof(ICompanyScoped.CompanyId))
                .OnDelete(DeleteBehavior.Restrict);

            var row = Expression.Parameter(entityType.ClrType, "row");
            var companyId = Expression.Convert(Expression.Property(row, nameof(ICompanyScoped.CompanyId)), typeof(Guid?));
            var belongsToCompany = Expression.Equal(companyId, currentCompany.Body);
            entity.HasQueryFilter(TenantFilter, Expression.Lambda(belongsToCompany, row));
        }
    }

    private static void ConfigureAuditColumns(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var entity = modelBuilder.Entity(entityType.ClrType);
            entity.Property(nameof(BaseEntity.CreatedAt)).HasColumnType("datetime(6)");
            entity.Property(nameof(BaseEntity.UpdatedAt))
                .HasColumnType("datetime(6)")
                .HasDefaultValueSql("CURRENT_TIMESTAMP(6)");
        }
    }

    private static void UseUuid7Keys(ModelBuilder modelBuilder)
    {
        foreach (var property in modelBuilder.Model
            .GetEntityTypes()
            .Where(entity => entity.ClrType != typeof(Companies))
            .Select(entity => entity.FindPrimaryKey())
            .Where(key => key is { Properties.Count: 1 })
            .Select(key => key!.Properties[0])
            .Where(property => property.ClrType == typeof(Guid)))
        {
            property.SetValueGeneratorFactory((_, _) => new Uuid7ValueGenerator());
        }
    }

    private static string OneOf(string column, IEnumerable<string> values, bool allowNull = false)
    {
        var list = string.Join(", ", values.Select(value => $"'{value.Replace("'", "''", StringComparison.Ordinal)}'"));
        var membership = $"`{column}` IN ({list})";
        return allowNull ? $"(`{column}` IS NULL OR {membership})" : membership;
    }

    private sealed class Uuid7ValueGenerator : ValueGenerator<Guid>
    {
        public override bool GeneratesTemporaryValues => false;

        public override Guid Next(EntityEntry entry) => Guid.CreateVersion7();
    }
}
