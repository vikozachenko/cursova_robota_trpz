using System.Security.Claims;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

public static class PrincipalExtensions
{
    public static long UserId(this ClaimsPrincipal p) =>
        long.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public static string RoleName(this ClaimsPrincipal p) => p.FindFirstValue(ClaimTypes.Role) ?? "";
    public static bool IsStaff(this ClaimsPrincipal p) =>
        p.IsInRole(RoleNames.Administrator) || p.IsInRole(RoleNames.Operator) || p.IsInRole(RoleNames.Technician);
}
