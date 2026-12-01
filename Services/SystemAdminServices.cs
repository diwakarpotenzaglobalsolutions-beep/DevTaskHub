using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using DevTaskHubBackend.Exceptions;
using DevTaskHubBackend.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace DevTaskHubBackend.Services;

public interface ISystemAdminServices
{
    Task<SystemAdminDto> AddAsync(AddSystemAdminDto request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SystemAdminDto>> GetAdminsAsync(CancellationToken cancellationToken);
    Task<SystemAdminProfileDto> GetMyProfileAsync(Guid platformAdminId, CancellationToken cancellationToken);
    Task<SystemAdminProfileDto> UpdateMyProfileAsync(Guid platformAdminId, UpdateSystemAdminProfileDto request, CancellationToken cancellationToken);
    Task<SystemSettingsDto> GetSettingsAsync(CancellationToken cancellationToken);
    Task<SystemSettingsDto> UpdateSettingsAsync(Guid platformAdminId, UpdateSystemSettingsDto request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken cancellationToken);
    Task<SubscriptionPlanDto> AddPlanAsync(Guid platformAdminId, AddSubscriptionPlanDto request, CancellationToken cancellationToken);
    Task<SubscriptionPlanDto> UpdatePlanAsync(Guid planId, UpdateSubscriptionPlanDto request, CancellationToken cancellationToken);
    Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(SubscriptionSearchDto request, CancellationToken cancellationToken);
    Task<SubscriptionDto> AddSubscriptionAsync(Guid platformAdminId, AddSubscriptionDto request, CancellationToken cancellationToken);
    Task<SubscriptionDto> UpdateSubscriptionAsync(Guid subscriptionId, UpdateSubscriptionDto request, CancellationToken cancellationToken);
    Task<IReadOnlyList<CompanyAdminAuthenticatorDto>> GetCompanyAdminsAsync(Guid companyId, CancellationToken cancellationToken);
    Task ResetCompanyAdminAuthenticatorAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class SystemAdminServices(MySqlDbContext db) : ISystemAdminServices
{
    public async Task<SystemAdminDto> AddAsync(AddSystemAdminDto request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var admin = new PlatformAdmins
        {
            FullName = request.FullName.Trim(),
            Email = SaasCredentials.Email(request.Email),
            IsActive = true,
            CreatedAt = now
        };
        admin.PasswordHash = new PasswordHasher<PlatformAdmins>().HashPassword(admin, request.Password);
        var profile = new SystemAdminProfile
        {
            PlatformAdminId = admin.PlatformAdminId,
            PhoneNumber = Clean(request.PhoneNumber),
            Designation = Clean(request.Designation),
            CreatedAt = now
        };

        db.PlatformAdmins.Add(admin);
        db.SystemAdminProfiles.Add(profile);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            throw new AppException(StatusCodes.Status409Conflict, "A system admin with this email already exists.");
        }

        return ToAdmin(admin, profile);
    }

    public async Task<IReadOnlyList<SystemAdminDto>> GetAdminsAsync(CancellationToken cancellationToken)
    {
        return await db.PlatformAdmins.AsNoTracking()
            .OrderBy(admin => admin.FullName)
            .Select(admin => new SystemAdminDto(
                admin.PlatformAdminId,
                admin.FullName,
                admin.Email,
                db.SystemAdminProfiles.Where(profile => profile.PlatformAdminId == admin.PlatformAdminId)
                    .Select(profile => profile.PhoneNumber).FirstOrDefault(),
                db.SystemAdminProfiles.Where(profile => profile.PlatformAdminId == admin.PlatformAdminId)
                    .Select(profile => profile.Designation).FirstOrDefault(),
                admin.IsActive,
                admin.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<SystemAdminProfileDto> GetMyProfileAsync(Guid platformAdminId, CancellationToken cancellationToken)
    {
        var admin = await RequiredAdminAsync(platformAdminId, cancellationToken);
        var profile = await ProfileAsync(admin.PlatformAdminId, cancellationToken);
        return ToProfile(admin, profile);
    }

    public async Task<SystemAdminProfileDto> UpdateMyProfileAsync(Guid platformAdminId, UpdateSystemAdminProfileDto request, CancellationToken cancellationToken)
    {
        var admin = await RequiredAdminAsync(platformAdminId, cancellationToken);
        var profile = await ProfileAsync(admin.PlatformAdminId, cancellationToken);
        var now = DateTime.UtcNow;
        admin.FullName = request.FullName.Trim();
        admin.UpdatedAt = now;
        profile.PhoneNumber = Clean(request.PhoneNumber);
        profile.Designation = Clean(request.Designation);
        profile.Address = Clean(request.Address);
        profile.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        return ToProfile(admin, profile);
    }

    public async Task<SystemSettingsDto> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var settings = await SettingsAsync(cancellationToken);
        return ToSettings(settings);
    }

    public async Task<SystemSettingsDto> UpdateSettingsAsync(Guid platformAdminId, UpdateSystemSettingsDto request, CancellationToken cancellationToken)
    {
        await RequiredAdminAsync(platformAdminId, cancellationToken);
        var settings = await SettingsAsync(cancellationToken);
        settings.PlatformName = request.PlatformName.Trim();
        settings.SupportEmail = SaasCredentials.Email(request.SupportEmail);
        settings.SupportPhone = Clean(request.SupportPhone);
        settings.Currency = request.Currency.Trim().ToUpperInvariant();
        settings.TrialDays = request.TrialDays;
        settings.UpdatedAt = DateTime.UtcNow;
        settings.UpdatedByPlatformAdminId = platformAdminId;
        await db.SaveChangesAsync(cancellationToken);
        return ToSettings(settings);
    }

    public async Task<IReadOnlyList<SubscriptionPlanDto>> GetPlansAsync(CancellationToken cancellationToken) =>
        await db.SubscriptionPlans.AsNoTracking()
            .OrderBy(plan => plan.DurationMonths).ThenBy(plan => plan.PlanName)
            .Select(plan => new SubscriptionPlanDto(plan.SubscriptionPlanId, plan.PlanName, plan.DurationMonths,
                SubscriptionPlan.DurationLabel(plan.DurationMonths), plan.Amount, plan.EmployeeLimit, plan.IsActive))
            .ToListAsync(cancellationToken);

    public async Task<SubscriptionPlanDto> AddPlanAsync(Guid platformAdminId, AddSubscriptionPlanDto request, CancellationToken cancellationToken)
    {
        await RequiredAdminAsync(platformAdminId, cancellationToken);
        var plan = new SubscriptionPlan
        {
            PlanName = request.PlanName.Trim(),
            DurationMonths = Duration(request.DurationMonths),
            Amount = request.Amount,
            EmployeeLimit = request.EmployeeLimit,
            CreatedByPlatformAdminId = platformAdminId,
            CreatedAt = DateTime.UtcNow
        };
        db.SubscriptionPlans.Add(plan);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            throw new AppException(StatusCodes.Status409Conflict, "A subscription plan with this name already exists.");
        }

        return ToPlan(plan);
    }

    public async Task<SubscriptionPlanDto> UpdatePlanAsync(Guid planId, UpdateSubscriptionPlanDto request, CancellationToken cancellationToken)
    {
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(row => row.SubscriptionPlanId == planId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "The subscription plan was not found.");
        plan.PlanName = request.PlanName.Trim();
        plan.DurationMonths = Duration(request.DurationMonths);
        plan.Amount = request.Amount;
        plan.EmployeeLimit = request.EmployeeLimit;
        plan.IsActive = request.IsActive!.Value;
        plan.UpdatedAt = DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            throw new AppException(StatusCodes.Status409Conflict, "A subscription plan with this name already exists.");
        }

        return ToPlan(plan);
    }

    public async Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(SubscriptionSearchDto request, CancellationToken cancellationToken)
    {
        var subscriptions = db.Subscriptions.AsNoTracking();
        if (request.CompanyId is Guid companyId)
            subscriptions = subscriptions.Where(subscription => subscription.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = SubscriptionStatus(request.Status);
            subscriptions = subscriptions.Where(subscription => subscription.Status == status);
        }

        return await subscriptions.OrderByDescending(subscription => subscription.StartsOn)
            .ThenByDescending(subscription => subscription.SubscriptionId)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(subscription => new SubscriptionDto(
                subscription.SubscriptionId,
                subscription.CompanyId,
                db.Companies.Where(company => company.CompanyId == subscription.CompanyId).Select(company => company.CompanyName).FirstOrDefault() ?? string.Empty,
                db.Companies.Where(company => company.CompanyId == subscription.CompanyId).Select(company => company.CompanyCode).FirstOrDefault() ?? string.Empty,
                subscription.PlanName,
                subscription.Amount,
                subscription.EmployeeLimit,
                subscription.StartsOn,
                subscription.EndsOn,
                subscription.Status,
                subscription.Notes,
                subscription.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<SubscriptionDto> AddSubscriptionAsync(Guid platformAdminId, AddSubscriptionDto request, CancellationToken cancellationToken)
    {
        await RequiredAdminAsync(platformAdminId, cancellationToken);
        var plan = await ActivePlanAsync(request.SubscriptionPlanId, cancellationToken);
        var startsOn = request.StartsOn ?? CompanyAccess.IndiaToday();
        var subscription = new Subscription
        {
            CompanyId = request.CompanyId,
            SubscriptionPlanId = plan.SubscriptionPlanId,
            PlanName = plan.PlanName,
            Amount = plan.Amount,
            EmployeeLimit = plan.EmployeeLimit,
            StartsOn = startsOn,
            EndsOn = Subscription.EndOn(startsOn, plan.DurationMonths),
            Status = Subscription.Active,
            Notes = Clean(request.Notes),
            CreatedByPlatformAdminId = platformAdminId,
            CreatedAt = DateTime.UtcNow
        };
        ValidateSubscription(subscription);
        await RequireCompanyAsync(subscription.CompanyId, cancellationToken);
        await SaveSubscriptionAsync(subscription, expireOtherActive: true, cancellationToken);
        return await SubscriptionDtoAsync(subscription.SubscriptionId, cancellationToken);
    }

    public async Task<SubscriptionDto> UpdateSubscriptionAsync(Guid subscriptionId, UpdateSubscriptionDto request, CancellationToken cancellationToken)
    {
        var subscription = await db.Subscriptions.SingleOrDefaultAsync(row => row.SubscriptionId == subscriptionId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "The subscription was not found.");
        var plan = await ActivePlanAsync(request.SubscriptionPlanId, cancellationToken);
        var startsOn = request.StartsOn ?? subscription.StartsOn;
        subscription.CompanyId = request.CompanyId;
        subscription.SubscriptionPlanId = plan.SubscriptionPlanId;
        subscription.PlanName = plan.PlanName;
        subscription.Amount = plan.Amount;
        subscription.EmployeeLimit = plan.EmployeeLimit;
        subscription.StartsOn = startsOn;
        subscription.EndsOn = Subscription.EndOn(startsOn, plan.DurationMonths);
        subscription.Status = SubscriptionStatus(request.Status);
        subscription.Notes = Clean(request.Notes);
        subscription.UpdatedAt = DateTime.UtcNow;
        ValidateSubscription(subscription);
        await RequireCompanyAsync(subscription.CompanyId, cancellationToken);
        await SaveSubscriptionAsync(subscription, expireOtherActive: subscription.Status == Subscription.Active, cancellationToken);
        return await SubscriptionDtoAsync(subscription.SubscriptionId, cancellationToken);
    }

    private async Task SaveSubscriptionAsync(Subscription subscription, bool expireOtherActive, CancellationToken cancellationToken)
    {
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (expireOtherActive)
            {
                var now = DateTime.UtcNow;
                await db.Subscriptions.Where(row => row.CompanyId == subscription.CompanyId &&
                        row.SubscriptionId != subscription.SubscriptionId && row.Status == Subscription.Active)
                    .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, Subscription.Expired)
                        .SetProperty(row => row.UpdatedAt, now), cancellationToken);
            }

            if (db.Entry(subscription).State == EntityState.Detached)
                db.Subscriptions.Add(subscription);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private async Task<SubscriptionDto> SubscriptionDtoAsync(Guid subscriptionId, CancellationToken cancellationToken)
    {
        return await db.Subscriptions.AsNoTracking().Where(subscription => subscription.SubscriptionId == subscriptionId)
            .Select(subscription => new SubscriptionDto(
                subscription.SubscriptionId,
                subscription.CompanyId,
                db.Companies.Where(company => company.CompanyId == subscription.CompanyId).Select(company => company.CompanyName).First(),
                db.Companies.Where(company => company.CompanyId == subscription.CompanyId).Select(company => company.CompanyCode).First(),
                subscription.PlanName,
                subscription.Amount,
                subscription.EmployeeLimit,
                subscription.StartsOn,
                subscription.EndsOn,
                subscription.Status,
                subscription.Notes,
                subscription.CreatedAt))
            .SingleAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CompanyAdminAuthenticatorDto>> GetCompanyAdminsAsync(
        Guid companyId, CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            throw new AppException(StatusCodes.Status400BadRequest, "A valid company id is required.");

        var company = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(row => row.CompanyId == companyId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "The company was not found.");

        return await db.Users.AsNoTracking()
            .IgnoreQueryFilters([MySqlDbContext.TenantFilter])
            .Where(user => user.CompanyId == companyId && user.RoleId == UserRoles.AdminId && !user.IsDeleted)
            .OrderBy(user => user.FullName)
            .Select(user => new CompanyAdminAuthenticatorDto(
                user.UserID, company.CompanyId, company.CompanyCode, company.CompanyName,
                user.FullName, user.Email, user.IsActive, user.TotpEnabled))
            .ToListAsync(cancellationToken);
    }

    public async Task ResetCompanyAdminAuthenticatorAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            throw new AppException(StatusCodes.Status400BadRequest, "A valid user id is required.");

        var user = await db.Users.AsNoTracking()
            .IgnoreQueryFilters([MySqlDbContext.TenantFilter])
            .Where(row => row.UserID == userId && !row.IsDeleted)
            .Select(row => new { row.RoleId, row.TotpEnabled, row.TotpSecret })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null || user.RoleId != UserRoles.AdminId)
            throw new AppException(StatusCodes.Status404NotFound, "The company admin was not found.");
        if (!user.TotpEnabled && string.IsNullOrWhiteSpace(user.TotpSecret))
            throw new AppException(StatusCodes.Status400BadRequest, "Authenticator is not set up for this admin.");

        var now = DateTime.UtcNow;
        var changed = await db.Users.IgnoreQueryFilters([MySqlDbContext.TenantFilter])
            .Where(row => row.UserID == userId && !row.IsDeleted && row.RoleId == UserRoles.AdminId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.TotpEnabled, false)
                .SetProperty(row => row.TotpSecret, (string?)null)
                .SetProperty(row => row.LastTotpStep, (long?)null)
                .SetProperty(row => row.LoginChallengeHash, (string?)null)
                .SetProperty(row => row.LoginChallengeExpiresAt, (DateTime?)null)
                .SetProperty(row => row.RefreshToken, string.Empty)
                .SetProperty(row => row.RefreshTokenExpiry, now)
                .SetProperty(row => row.UpdatedAt, now), cancellationToken);
        if (changed != 1)
            throw new AppException(StatusCodes.Status404NotFound, "The company admin was not found.");
    }

    private async Task<PlatformAdmins> RequiredAdminAsync(Guid platformAdminId, CancellationToken cancellationToken) =>
        await db.PlatformAdmins.SingleOrDefaultAsync(admin => admin.PlatformAdminId == platformAdminId && admin.IsActive, cancellationToken)
        ?? throw new AppException(StatusCodes.Status401Unauthorized, "An active system admin is required.");

    private async Task<SystemAdminProfile> ProfileAsync(Guid platformAdminId, CancellationToken cancellationToken)
    {
        var profile = await db.SystemAdminProfiles.SingleOrDefaultAsync(row => row.PlatformAdminId == platformAdminId, cancellationToken);
        if (profile is not null)
            return profile;

        profile = new SystemAdminProfile { PlatformAdminId = platformAdminId, CreatedAt = DateTime.UtcNow };
        db.SystemAdminProfiles.Add(profile);
        await db.SaveChangesAsync(cancellationToken);
        return profile;
    }

    private async Task<SystemSetting> SettingsAsync(CancellationToken cancellationToken)
    {
        var settings = await db.SystemSettings.SingleOrDefaultAsync(row => row.SystemSettingId == SystemSetting.DefaultId, cancellationToken);
        if (settings is not null)
            return settings;

        settings = new SystemSetting { CreatedAt = DateTime.UtcNow };
        db.SystemSettings.Add(settings);
        await db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private async Task RequireCompanyAsync(Guid companyId, CancellationToken cancellationToken)
    {
        if (!await db.Companies.AsNoTracking().AnyAsync(company => company.CompanyId == companyId, cancellationToken))
            throw new AppException(StatusCodes.Status404NotFound, "The company was not found.");
    }

    private async Task<SubscriptionPlan> ActivePlanAsync(Guid? planId, CancellationToken cancellationToken)
    {
        var plan = await db.SubscriptionPlans.AsNoTracking()
            .SingleOrDefaultAsync(row => row.SubscriptionPlanId == planId, cancellationToken)
            ?? throw new AppException(StatusCodes.Status404NotFound, "The subscription plan was not found.");
        if (!plan.IsActive)
            throw new AppException(StatusCodes.Status400BadRequest, "This subscription plan is inactive.");
        return plan;
    }

    private static int Duration(int? months)
    {
        if (months is int value && SubscriptionPlan.Durations.Contains(value))
            return value;
        throw new AppException(StatusCodes.Status400BadRequest, "Duration must be 6, 12, 24, or 60 months.");
    }

    private static SubscriptionPlanDto ToPlan(SubscriptionPlan plan) =>
        new(plan.SubscriptionPlanId, plan.PlanName, plan.DurationMonths, SubscriptionPlan.DurationLabel(plan.DurationMonths),
            plan.Amount, plan.EmployeeLimit, plan.IsActive);

    private static void ValidateSubscription(Subscription subscription)
    {
        if (subscription.EndsOn < subscription.StartsOn)
            throw new AppException(StatusCodes.Status400BadRequest, "The subscription end date must be on or after the start date.");
    }

    private static string SubscriptionStatus(string status)
    {
        var match = Subscription.Statuses.FirstOrDefault(value => value.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));
        return match ?? throw new AppException(StatusCodes.Status400BadRequest, "Status must be Active, Expired, or Cancelled.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static SystemAdminDto ToAdmin(PlatformAdmins admin, SystemAdminProfile profile) =>
        new(admin.PlatformAdminId, admin.FullName, admin.Email, profile.PhoneNumber, profile.Designation, admin.IsActive, admin.CreatedAt);

    private static SystemAdminProfileDto ToProfile(PlatformAdmins admin, SystemAdminProfile profile) =>
        new(admin.PlatformAdminId, admin.FullName, admin.Email, profile.PhoneNumber, profile.Designation, profile.Address,
            admin.IsActive, admin.TotpSecretProtected is not null);

    private static SystemSettingsDto ToSettings(SystemSetting settings) =>
        new(settings.PlatformName, settings.SupportEmail, settings.SupportPhone, settings.Currency, settings.TrialDays, settings.UpdatedAt);
}
