using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Caching.Memory;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

public class ZoneGeo
{
    public long ZoneId { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>Кільце полігона: список [lat, lon].</summary>
    public List<double[]> Ring { get; set; } = new();
    public double[] Center => Ring.Count > 0 ? Geo.Centroid(Ring) : new[] { 0.0, 0.0 };
}

public class ZoneSet
{
    public List<ZoneGeo> Zones { get; set; } = new();
    /// <summary>true, якщо в БД першою координатою POLYGON збережено широту.</summary>
    public bool LatFirst { get; set; }
}

/// <summary>
/// Робота з просторовим полем ZONE.geographic_boundaries (POLYGON).
/// EF Core Provider не мапить це поле, тому геометрія читається через ST_AsGeoJSON, а записується через ST_GeomFromText (сирий SQL, структура таблиці не змінюється).
/// Перевірка «точка в зоні» виконується в C# (ray casting) — це уникає проблем з порядком осей у MySQL.
/// </summary>
public class ZoneService
{
    private const string CacheKey = "zones.v1";
    private readonly MicroMobilityContext _db;
    private readonly IMemoryCache _cache;
    private readonly AuditService _audit;

    public ZoneService(MicroMobilityContext db, IMemoryCache cache, AuditService audit) { _db = db; _cache = cache; _audit = audit; }

    public void Invalidate() => _cache.Remove(CacheKey);

    public async Task<ZoneSet> LoadAsync()
    {
        if (_cache.TryGetValue(CacheKey, out ZoneSet? cached) && cached != null) return cached;
        var set = await ReadAsync();
        _cache.Set(CacheKey, set, TimeSpan.FromMinutes(5));
        return set;
    }

    private DbCommand NewCommand(DbConnection conn, string sql)
    {
        var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        var tx = _db.Database.CurrentTransaction?.GetDbTransaction();
        if (tx != null) cmd.Transaction = tx;
        return cmd;
    }

    private static void Param(DbCommand cmd, string name, object? value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private async Task<ZoneSet> ReadAsync()
    {
        var set = new ZoneSet();
        var conn = _db.Database.GetDbConnection();
        bool wasClosed = conn.State != ConnectionState.Open;
        if (wasClosed) await conn.OpenAsync();
        try
        {
            using var cmd = NewCommand(conn, "SELECT zone_id, zone_name, zone_type, status, description, ST_AsGeoJSON(geographic_boundaries) FROM ZONE ORDER BY zone_id");
            using var r = await cmd.ExecuteReaderAsync();
            var raw = new List<(ZoneGeo z, List<double[]> xy)>();
            while (await r.ReadAsync())
            {
                var z = new ZoneGeo
                {
                    ZoneId = Convert.ToInt64(r.GetValue(0)),
                    Name = Convert.ToString(r.GetValue(1)) ?? "",
                    Type = Convert.ToString(r.GetValue(2)) ?? "",
                    Status = Convert.ToString(r.GetValue(3)) ?? "",
                    Description = r.IsDBNull(4) ? null : Convert.ToString(r.GetValue(4))
                };
                var json = r.IsDBNull(5) ? null : Convert.ToString(r.GetValue(5));
                raw.Add((z, ParseRing(json)));
            }
            // Визначаємо порядок осей за першою точкою (для Києва широта ≈ 50 > довгота ≈ 30).
            var first = raw.Select(x => x.xy).FirstOrDefault(x => x.Count > 0);
            set.LatFirst = first != null && first[0][0] > first[0][1];
            foreach (var (z, xy) in raw)
            {
                z.Ring = xy.Select(p => set.LatFirst ? new[] { p[0], p[1] } : new[] { p[1], p[0] }).ToList();
                set.Zones.Add(z);
            }
        }
        finally { if (wasClosed) await conn.CloseAsync(); }
        return set;
    }

    private static List<double[]> ParseRing(string? geoJson)
    {
        var ring = new List<double[]>();
        if (string.IsNullOrWhiteSpace(geoJson)) return ring;
        using var doc = JsonDocument.Parse(geoJson);
        var coords = doc.RootElement.GetProperty("coordinates");
        foreach (var pt in coords[0].EnumerateArray())
            ring.Add(new[] { pt[0].GetDouble(), pt[1].GetDouble() });
        return ring;
    }

    public async Task<List<ZoneGeo>> ContainingAsync(double lat, double lon)
    {
        var set = await LoadAsync();
        return set.Zones.Where(z => z.Status == "active" && Geo.InRing(z.Ring, lat, lon))
                        .OrderBy(z => Geo.Area(z.Ring)).ToList();
    }

    /// <summary>Зона початку поїздки: транспорт має бути всередині активної зони і не в обмеженій.</summary>
    public async Task<Result<ZoneGeo>> ResolveStartAsync(double lat, double lon)
    {
        var zones = await ContainingAsync(lat, lon);
        if (zones.Count == 0) return Result<ZoneGeo>.Fail("Транспорт розташований поза зонами використання — почати поїздку неможливо.");
        if (zones.Any(z => z.Type == "restricted")) return Result<ZoneGeo>.Fail("Транспорт розташований в обмеженій зоні — початок поїздки заборонено.");
        return Result<ZoneGeo>.Success(zones.FirstOrDefault(z => z.Type == "parking") ?? zones.First());
    }

    /// <summary>Зона завершення: лише активна зона паркування і не обмежена.</summary>
    public async Task<Result<ZoneGeo>> ResolveEndAsync(double lat, double lon)
    {
        var zones = await ContainingAsync(lat, lon);
        if (zones.Any(z => z.Type == "restricted"))
            return Result<ZoneGeo>.Fail("Це обмежена зона: тут не можна завершувати поїздку. Оберіть зону паркування.");
        var parking = zones.FirstOrDefault(z => z.Type == "parking");
        if (parking == null)
            return Result<ZoneGeo>.Fail("Завершити поїздку можна лише у зоні паркування. Оберіть позначену на карті зону паркування.");
        return Result<ZoneGeo>.Success(parking);
    }

    // ---------- Адміністрування зон (UC-13) ----------

    private static string Pt(double lat, double lon, bool latFirst) => latFirst
        ? $"{lat.ToString("F6", CultureInfo.InvariantCulture)} {lon.ToString("F6", CultureInfo.InvariantCulture)}"
        : $"{lon.ToString("F6", CultureInfo.InvariantCulture)} {lat.ToString("F6", CultureInfo.InvariantCulture)}";

    /// <summary>WKT полігона: або намальована на карті ламана (poly), або прямокутник із чотирьох координат.</summary>
    private static string Wkt(ZoneFormViewModel m, bool latFirst, List<double[]>? poly)
    {
        if (poly != null)
        {
            var pts = poly.Select(p => Pt(p[0], p[1], latFirst)).ToList();
            pts.Add(pts[0]);
            return $"POLYGON(({string.Join(", ", pts)}))";
        }
        return $"POLYGON(({Pt(m.South, m.West, latFirst)}, {Pt(m.South, m.East, latFirst)}, {Pt(m.North, m.East, latFirst)}, {Pt(m.North, m.West, latFirst)}, {Pt(m.South, m.West, latFirst)}))";
    }

    /// <summary>Розбирає точки полігона з рядка «lat,lon;lat,lon;…». Порожній рядок — полігон не задано (null без помилки).</summary>
    private static (List<double[]>? Ring, string? Error) ParsePolygon(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return (null, null);
        var ring = new List<double[]>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var xy = part.Split(',', StringSplitOptions.TrimEntries);
            if (xy.Length != 2 || !double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                               || !double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
                return (null, "Некоректні координати точок полігона.");
            if (double.IsNaN(lat) || double.IsNaN(lon) || lat is < -90 or > 90 || lon is < -180 or > 180)
                return (null, "Координати точок полігона поза допустимим діапазоном.");
            ring.Add(new[] { lat, lon });
        }
        if (ring.Count < 3) return (null, "Полігон має містити щонайменше 3 точки.");
        if (ring.Count > 200) return (null, "Забагато точок полігона (максимум 200).");
        // Спершу самоперетин: у симетричного «бантика» площа теж нульова, але причина інша (M06).
        if (Geo.SelfIntersects(ring)) return (null, "Сторони полігона перетинаються — розташуйте точки по колу, без «бантика».");
        if (Geo.Area(ring) < 1e-8 || Geo.MinWidthMeters(ring) < 5) return (null, "Площа зони нульова або надто мала: точки лежать майже на одній лінії.");
        return (ring, null);
    }

    private static string? ValidateForm(ZoneFormViewModel m, bool hasPolygon)
    {
        if (!St.Zone.Contains(m.ZoneType)) return "Недопустимий тип зони.";
        if (!St.ActiveInactive.Contains(m.Status)) return "Недопустимий статус зони.";
        if (m.UpdateBounds && !hasPolygon)
        {
            if (m.South >= m.North) return "Південна межа має бути меншою за північну.";
            if (m.West >= m.East) return "Західна межа має бути меншою за східну.";
        }
        return null;
    }

    public async Task<Result<long>> CreateAsync(ZoneFormViewModel m, long adminId)
    {
        var (poly, polyErr) = ParsePolygon(m.PolygonPoints);
        if (polyErr != null) return Result<long>.Fail(polyErr);
        m.UpdateBounds = true;
        var err = ValidateForm(m, poly != null);
        if (err != null) return Result<long>.Fail(err);
        var zoneName = m.ZoneName.Trim();
        if (await _db.Zones.AnyAsync(z => z.ZoneName == zoneName)) return Result<long>.Fail("Зона з такою назвою вже існує.");
        var set = await LoadAsync();
        var conn = _db.Database.GetDbConnection();
        bool wasClosed = conn.State != ConnectionState.Open;
        if (wasClosed) await conn.OpenAsync();
        long id;
        try
        {
            using (var cmd = NewCommand(conn, "INSERT INTO ZONE (zone_name, zone_type, geographic_boundaries, description, status) VALUES (@n, @t, ST_GeomFromText(@w), @d, @s)"))
            {
                Param(cmd, "@n", m.ZoneName.Trim()); Param(cmd, "@t", m.ZoneType); Param(cmd, "@w", Wkt(m, set.LatFirst, poly));
                Param(cmd, "@d", string.IsNullOrWhiteSpace(m.Description) ? null : m.Description.Trim()); Param(cmd, "@s", m.Status);
                await cmd.ExecuteNonQueryAsync();
            }
            using var idCmd = NewCommand(conn, "SELECT LAST_INSERT_ID()");
            id = Convert.ToInt64(await idCmd.ExecuteScalarAsync());
        }
        finally { if (wasClosed) await conn.CloseAsync(); }
        Invalidate();
        await _audit.LogAsync(adminId, "zone.created", "ZONE", id, $"Створено зону «{m.ZoneName}» ({m.ZoneType}).");
        return Result<long>.Success(id);
    }

    public async Task<Result> UpdateAsync(ZoneFormViewModel m, long adminId)
    {
        var (poly, polyErr) = ParsePolygon(m.PolygonPoints);
        if (polyErr != null) return Result.Fail(polyErr);
        if (poly != null) m.UpdateBounds = true; // намальований полігон завжди замінює межі
        var err = ValidateForm(m, poly != null);
        if (err != null) return Result.Fail(err);
        var zone = await _db.Zones.FirstOrDefaultAsync(z => z.ZoneId == m.ZoneId);
        if (zone == null) return Result.Fail("Зону не знайдено.");
        var zoneName = m.ZoneName.Trim();
        if (await _db.Zones.AnyAsync(z => z.ZoneName == zoneName && z.ZoneId != m.ZoneId)) return Result.Fail("Зона з такою назвою вже існує.");
        zone.ZoneName = m.ZoneName.Trim();
        zone.ZoneType = m.ZoneType;
        zone.Status = m.Status;
        zone.Description = string.IsNullOrWhiteSpace(m.Description) ? null : m.Description.Trim();
        await _db.SaveChangesAsync();

        if (m.UpdateBounds)
        {
            var set = await LoadAsync();
            var conn = _db.Database.GetDbConnection();
            bool wasClosed = conn.State != ConnectionState.Open;
            if (wasClosed) await conn.OpenAsync();
            try
            {
                using var cmd = NewCommand(conn, "UPDATE ZONE SET geographic_boundaries = ST_GeomFromText(@w) WHERE zone_id = @id");
                Param(cmd, "@w", Wkt(m, set.LatFirst, poly)); Param(cmd, "@id", zone.ZoneId);
                await cmd.ExecuteNonQueryAsync();
            }
            finally { if (wasClosed) await conn.CloseAsync(); }
        }
        Invalidate();
        await _audit.LogAsync(adminId, "zone.updated", "ZONE", zone.ZoneId, $"Оновлено зону «{zone.ZoneName}»{(m.UpdateBounds ? " (змінено межі)" : "")}.");
        return Result.Success();
    }

    public async Task<ZonesPage> ListAsync() => new ZonesPage
    {
        Zones = await _db.Zones.AsNoTracking().OrderBy(z => z.ZoneId).ToListAsync(),
        Geo = (await LoadAsync()).Zones
    };

    public async Task<ZoneFormViewModel?> GetFormAsync(long id)
    {
        var zone = await _db.Zones.AsNoTracking().FirstOrDefaultAsync(z => z.ZoneId == id);
        if (zone == null) return null;
        var geo = (await LoadAsync()).Zones.FirstOrDefault(z => z.ZoneId == id);
        var vm = new ZoneFormViewModel
        {
            ZoneId = zone.ZoneId, ZoneName = zone.ZoneName, ZoneType = zone.ZoneType, Description = zone.Description,
            Status = zone.Status, UpdateBounds = false
        };
        if (geo != null && geo.Ring.Count > 0)
        {
            vm.South = geo.Ring.Min(p => p[0]); vm.North = geo.Ring.Max(p => p[0]);
            vm.West = geo.Ring.Min(p => p[1]); vm.East = geo.Ring.Max(p => p[1]);
            // M07: вершини потрапляють у редактор у форматі «lat,lon;lat,lon;…», остання точка (повтор першої) не потрібна.
            var pts = geo.Ring.ToList();
            if (pts.Count > 1 && pts[0][0] == pts[^1][0] && pts[0][1] == pts[^1][1]) pts.RemoveAt(pts.Count - 1);
            vm.PolygonPoints = string.Join(";", pts.Select(p =>
                p[0].ToString("F6", CultureInfo.InvariantCulture) + "," + p[1].ToString("F6", CultureInfo.InvariantCulture)));
        }
        return vm;
    }
}
