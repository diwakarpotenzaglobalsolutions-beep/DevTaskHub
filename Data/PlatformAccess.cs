using System.Security.Claims;
using DevTaskHubBackend.Services;
using Microsoft.EntityFrameworkCore;

namespace DevTaskHubBackend.Data;

public static class PlatformAccess
{
    public const string Scheme = "PlatformBearer";
    public const string Policy = "PlatformAccess";

    internal static async Task<bool> IsActiveAdminAsync(
        ClaimsPrincipal? principal, MySqlDbContext context, CancellationToken cancellationToken)
    {
        var method = principal?.FindFirst("platformMfa")?.Value;
        var authenticatedWithTotp = method == "totp";
        var passwordOnly = method is "password" or "development-password";
        if (principal?.Identity?.IsAuthenticated != true ||
            principal.FindFirst("identityType")?.Value != "platform" ||
            principal.FindFirst(SaasCredentials.TokenTypeClaim)?.Value != SaasCredentials.PlatformAdmin ||
            (!authenticatedWithTotp && !passwordOnly) ||
            principal.HasClaim(claim => claim.Type == CurrentTenant.CompanyIdClaim) ||
            !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId) ||
            !Guid.TryParse(principal.FindFirst("platformAdminId")?.Value, out var platformId) || adminId != platformId ||
            adminId == Guid.Empty)
        {
            return false;
        }

        return await context.PlatformAdmins.AsNoTracking().AnyAsync(
            admin => admin.PlatformAdminId == adminId && admin.IsActive &&
                (authenticatedWithTotp ? admin.TotpSecretProtected != null : admin.TotpSecretProtected == null), cancellationToken);
    }
}
