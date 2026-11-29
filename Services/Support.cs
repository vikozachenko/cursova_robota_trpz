using System.Security.Claims;

namespace MicroMobility.Web.Services;

public class Result
{
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public static Result Success() => new() { Ok = true };
    public static Result Fail(string error) => new() { Ok = false, Error = error };
}

public class Result<T> : Result
{
    public T? Value { get; init; }
    public static Result<T> Success(T value) => new() { Ok = true, Value = value };
    public new static Result<T> Fail(string error) => new() { Ok = false, Error = error };
}

public static class Geo
{
    public static double DistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        double dLat = (lat2 - lat1) * Math.PI / 180, dLon = (lon2 - lon1) * Math.PI / 180;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    /// <summary>Точка в полігоні (ray casting). Кільце — список [lat, lon].</summary>
    public static bool InRing(IReadOnlyList<double[]> ring, double lat, double lon)
    {
        bool inside = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            double yi = ring[i][0], xi = ring[i][1], yj = ring[j][0], xj = ring[j][1];
            if ((yi > lat) != (yj > lat) && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }

    private static double Orient(double[] p, double[] q, double[] r) => (q[1] - p[1]) * (r[0] - q[0]) - (q[0] - p[0]) * (r[1] - q[1]);

    /// <summary>Чи перетинаються (не суміжні) сторони полігона — «бантик» не є коректною зоною.</summary>
    public static bool SelfIntersects(IReadOnlyList<double[]> ring)
    {
        int n = ring.Count;
        for (int i = 0; i < n; i++)
        {
            var a = ring[i]; var b = ring[(i + 1) % n];
            for (int j = i + 1; j < n; j++)
            {
                if (j == i + 1 || (i == 0 && j == n - 1)) continue; // суміжні сторони мають спільну вершину
                var c = ring[j]; var d = ring[(j + 1) % n];
                if (Orient(a, b, c) * Orient(a, b, d) < 0 && Orient(c, d, a) * Orient(c, d, b) < 0) return true;
            }
        }
        return false;
    }

    public static double Area(IReadOnlyList<double[]> ring)
    {
        double s = 0;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            s += ring[j][1] * ring[i][0] - ring[i][1] * ring[j][0];
        return Math.Abs(s) / 2;
    }

    public static double[] Centroid(IReadOnlyList<double[]> ring)
    {
        var pts = ring.Count > 1 && ring[0][0] == ring[^1][0] && ring[0][1] == ring[^1][1] ? ring.Take(ring.Count - 1).ToList() : ring.ToList();
        return new[] { pts.Average(p => p[0]), pts.Average(p => p[1]) };
    }
}

public static class PrincipalExtensions
{
    public static long UserId(this ClaimsPrincipal p) =>
        long.TryParse(p.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    public static string RoleName(this ClaimsPrincipal p) => p.FindFirstValue(ClaimTypes.Role) ?? "";
}
