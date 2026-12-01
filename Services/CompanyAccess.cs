using DevTaskHubBackend.Data;
using DevTaskHubBackend.Entities;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Services;

internal readonly record struct CompanySubscriptionState(bool HasSubscription, string? Message, string? PlanName,
    DateOnly? StartsOn, DateOnly? EndsOn, bool OnTrial = false, DateOnly? TrialEndsOn = null);

internal static class CompanyAccess
{
    public const string LogoUrl = "/api/Company/Logo";
    public const string PurchaseMessage =
        "Your company does not have an active subscription. Call to purchase a 6 month, 1 year, 2 year, or 5 year plan.";
    public const string RenewalMessage =
        "Your subscription has ended. Call to renew a 6 month, 1 year, 2 year, or 5 year plan.";

    public static DateOnly IndiaToday()
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
        return DateOnly.FromDateTime(local);
    }

    public static string? Logo(string? contentType) => string.IsNullOrEmpty(contentType) ? null : LogoUrl;

    public static async Task<CompanySubscriptionState> SubscriptionAsync(MySqlDbContext db, Guid companyId, CancellationToken cancellationToken)
    {
        var today = IndiaToday();
        await db.Subscriptions.Where(subscription => subscription.CompanyId == companyId &&
                subscription.Status == Subscription.Active && subscription.EndsOn < today)
            .ExecuteUpdateAsync(update => update.SetProperty(subscription => subscription.Status, Subscription.Expired)
                .SetProperty(subscription => subscription.UpdatedAt, DateTime.UtcNow), cancellationToken);

        var current = await db.Subscriptions.AsNoTracking()
            .Where(subscription => subscription.CompanyId == companyId && subscription.Status == Subscription.Active &&
                subscription.StartsOn <= today && subscription.EndsOn >= today)
            .OrderByDescending(subscription => subscription.EndsOn)
            .Select(subscription => new { subscription.PlanName, subscription.StartsOn, subscription.EndsOn })
            .FirstOrDefaultAsync(cancellationToken);
        if (current is not null)
            return new CompanySubscriptionState(true, null, current.PlanName, current.StartsOn, current.EndsOn);

        var hadSubscription = await db.Subscriptions.AsNoTracking()
            .AnyAsync(subscription => subscription.CompanyId == companyId, cancellationToken);
        if (!hadSubscription)
        {
            var trialEnds = await TrialEndsOnAsync(db, companyId, today, cancellationToken);
            if (trialEnds is DateOnly endsOn)
                return new CompanySubscriptionState(false, null, null, null, null, true, endsOn);
        }
        return new CompanySubscriptionState(false, hadSubscription ? RenewalMessage : PurchaseMessage, null, null, null);
    }

    private static async Task<DateOnly?> TrialEndsOnAsync(MySqlDbContext db, Guid companyId, DateOnly today, CancellationToken cancellationToken)
    {
        var trialDays = await db.SystemSettings.AsNoTracking()
            .Where(setting => setting.SystemSettingId == SystemSetting.DefaultId)
            .Select(setting => (int?)setting.TrialDays)
            .SingleOrDefaultAsync(cancellationToken) ?? 0;
        if (trialDays <= 0) return null;
        var createdAt = await db.Companies.AsNoTracking()
            .Where(company => company.CompanyId == companyId)
            .Select(company => (DateTime?)company.CreatedAt)
            .SingleOrDefaultAsync(cancellationToken);
        if (createdAt is not DateTime created) return null;
        var start = IndiaDate(created);
        var endsOn = start.AddDays(trialDays - 1);
        return today <= endsOn ? endsOn : null;
    }

    private static DateOnly IndiaDate(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));
        return DateOnly.FromDateTime(local);
    }
}
