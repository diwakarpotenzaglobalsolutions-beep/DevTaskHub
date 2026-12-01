using System.Security.Claims;

namespace DevTaskHubBackend.Data;

public interface ICurrentTenant
{
    Guid? CompanyId { get; }
}

public sealed class CurrentTenant(IHttpContextAccessor httpContextAccessor) : ICurrentTenant
{
    public const string CompanyIdClaim = "companyId";

    public Guid? CompanyId => Resolve(httpContextAccessor.HttpContext?.User);

    internal static Guid? Resolve(ClaimsPrincipal? principal)
    {
        var identity = principal?.Identity as ClaimsIdentity;
        if (identity?.IsAuthenticated != true)
            return null;

        var claims = identity.FindAll(CompanyIdClaim).ToArray();
        return claims.Length == 1 && Guid.TryParse(claims[0].Value, out var companyId) && companyId != Guid.Empty
            ? companyId
            : null;
    }
}
