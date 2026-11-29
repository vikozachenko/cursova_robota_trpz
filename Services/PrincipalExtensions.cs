using System.Security.Claims;

namespace MicroMobility.Web.Services;

public static class PrincipalExtensions
{
    public static long UserId(this ClaimsPrincipal p) =>
        long.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public static string RoleName(this ClaimsPrincipal p) => p.FindFirstValue(ClaimTypes.Role) ?? "";
}
