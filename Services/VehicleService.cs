using System.ComponentModel.DataAnnotations;
using System.Data;
using MicroMobility.Web.Data;
using MicroMobility.Web.Models;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Policies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MicroMobility.Web.Services;

public class VehicleFilter
{
    public long? TypeId { get; set; }
    public string? Status { get; set; }
    public string? Condition { get; set; }
    public string? Q { get; set; }
    [Display(Name = "Заряд від, %"), Range(0, 100, ErrorMessage = "Заряд від: ціле число від 0 до 100.")]
    public int? MinBattery { get; set; }
    [Display(Name = "Широта"), Range(-90.0, 90.0, ErrorMessage = "Широта має бути від −90 до 90.")]
    public double? Lat { get; set; }
    [Display(Name = "Довгота"), Range(-180.0, 180.0, ErrorMessage = "Довгота має бути від −180 до 180.")]
    public double? Lon { get; set; }
}

public class VehicleRow
{
    public Vehicle Vehicle { get; init; } = null!;
    public double? DistanceKm { get; init; }
}

/// <summary>UC-03/04/12: пошук, фільтрація та облік транспорту. Також правила доступності (бізнес-правила 1–4, 12–13).</summary>
public class VehicleService
{
    private readonly MicroMobilityContext _db;
    private readonly AuditService _audit;
    private readonly AppSettings _cfg;
    private readonly ZoneService _zones;

    public VehicleService(MicroMobilityContext db, AuditService audit, IOptions<AppSettings> cfg, ZoneService zones)
    { _db = db; _audit = audit; _cfg = cfg.Value; _zones = zones; }

    public int LowBatteryThreshold => _cfg.LowBatteryThreshold;

    public bool IsLowBattery(Vehicle v) => v.BatteryLevel != null && v.BatteryLevel < _cfg.LowBatteryThreshold;

    /// <summary>Статус «вільного» транспорту: доступний, якщо немає несправності та критично низького заряду.</summary>
    public static string IdleStatus(Vehicle v, int lowBattery) => VehiclePolicies.For(v).IdleStatus(v, lowBattery);

    public string IdleStatus(Vehicle v) => IdleStatus(v, _cfg.LowBatteryThreshold);

    public async Task<List<VehicleRow>> SearchAsync(VehicleFilter f, int take = 300)
    {
        var q = _db.Vehicles.AsNoTracking().Include(v => v.VehicleType).AsQueryable();
        if (f.TypeId.HasValue) q = q.Where(v => v.TypeId == f.TypeId.Value);
        if (!string.IsNullOrWhiteSpace(f.Status)) q = q.Where(v => v.Status == f.Status);
        if (!string.IsNullOrWhiteSpace(f.Condition)) q = q.Where(v => v.TechnicalCondition == f.Condition);
        if (!string.IsNullOrWhiteSpace(f.Q)) { var s = f.Q.Trim(); q = q.Where(v => v.RegistrationNumber.Contains(s)); }
        if (f.MinBattery.HasValue) { var mb = (byte)Math.Clamp(f.MinBattery.Value, 0, 100); q = q.Where(v => v.BatteryLevel != null && v.BatteryLevel >= mb); }
        var list = await q.OrderBy(v => v.RegistrationNumber).Take(take).ToListAsync();

        var rows = list.Select(v => new VehicleRow
        {
            Vehicle = v,
            DistanceKm = f.Lat.HasValue && f.Lon.HasValue && v.Latitude.HasValue && v.Longitude.HasValue
                ? Geo.DistanceKm(f.Lat.Value, f.Lon.Value, (double)v.Latitude.Value, (double)v.Longitude.Value) : null
        }).ToList();
        if (f.Lat.HasValue && f.Lon.HasValue) rows = rows.OrderBy(r => r.DistanceKm ?? double.MaxValue).ToList();
        return rows;
    }

    public Task<Vehicle?> GetAsync(long id) =>
        _db.Vehicles.AsNoTracking().Include(v => v.VehicleType).FirstOrDefaultAsync(v => v.VehicleId == id);

    public Task<List<VehicleType>> TypesAsync() => _db.VehicleTypes.AsNoTracking().OrderBy(t => t.TypeId).ToListAsync();

    public Task<List<VehicleType>> TypesWithVehiclesAsync() =>
        _db.VehicleTypes.AsNoTracking().Include(t => t.Vehicles).OrderBy(t => t.TypeId).ToListAsync();

    public async Task<VehicleTypeFormViewModel?> GetTypeFormAsync(long id)
    {
        var t = await _db.VehicleTypes.AsNoTracking().FirstOrDefaultAsync(x => x.TypeId == id);
        return t == null ? null : new VehicleTypeFormViewModel { TypeId = t.TypeId, TypeName = t.TypeName, Description = t.Description };
    }

    /// <summary>Головна сторінка: лічильники й картки. «Доступний» у базі ще не означає, що можна почати поїздку — зона теж важлива.</summary>
    public async Task<HomeViewModel> GetHomeAsync()
    {
        var available = await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType)
            .Where(v => v.Status == "available").OrderBy(v => v.RegistrationNumber).ToListAsync();
        var notes = new Dictionary<long, string?>();
        foreach (var v in available)
            notes[v.VehicleId] = await BookingNoteAsync(v);
        return new HomeViewModel
        {
            Total = await _db.Vehicles.CountAsync(),
            Available = notes.Count(n => n.Value == null),
            Types = await _db.VehicleTypes.CountAsync(),
            Zones = await _db.Zones.CountAsync(z => z.Status == "active"),
            Vehicles = available.Take(24).ToList(),
            Notes = notes
        };
    }

    /// <summary>Чи можна забронювати транспорт за статусом/станом/зарядом (без перевірки конфліктів бронювань).</summary>
    public string? BookingBlockReason(Vehicle v)
    {
        if (v.Status == "in_use") return "Транспорт зараз використовується в поїздці.";
        if (v.Status == "reserved") return "Транспорт уже заброньовано.";
        if (v.Status == "maintenance") return "Транспорт на технічному обслуговуванні.";
        if (v.Status != "available") return "Транспорт недоступний для бронювання.";
        var reason = VehiclePolicies.For(v).BlockReason(v, _cfg.LowBatteryThreshold);
        if (reason != null) return reason;
        if (v.Latitude == null || v.Longitude == null) return "У транспорту немає відомих координат.";
        return null;
    }

    /// <summary>Повна причина, чому транспорт зараз не можна забронювати: статус, стан, заряд і зона. null — можна.</summary>
    public async Task<string?> BookingNoteAsync(Vehicle v)
    {
        var why = BookingBlockReason(v);
        if (why != null) return why;
        var start = await _zones.ResolveStartAsync((double)v.Latitude!.Value, (double)v.Longitude!.Value);
        return start.Ok ? null : start.Error;
    }

    /// <summary>Чи придатний транспорт для старту поїздки: стан, заряд, координати (статус не перевіряється — він «reserved» за бронюванням).</summary>
    public string? StartBlockReason(Vehicle v) => VehiclePolicies.For(v).BlockReason(v, _cfg.LowBatteryThreshold);

    /// <summary>Щоб причину можна було вставити посеред речення: «Транспорт несправний.» → «транспорт несправний.»</summary>
    public static string LowerFirst(string text) => text.Length == 0 ? text : char.ToLower(text[0]) + text[1..];

    /// <summary>UC-14: оператор виводить вільний транспорт з обігу або повертає його. Транспорт у поїздці, броні чи на ТО не чіпаємо.</summary>
    public async Task<Result> SetStatusByStaffAsync(long staffId, long vehicleId, string target, string? reason)
    {
        var res = await TrySetStatusByStaffAsync(staffId, vehicleId, target, reason);
        if (!res.Ok) await _audit.LogFailureAsync(staffId, "vehicle.set_status", "VEHICLE", vehicleId, $"Зміну статусу на «{target}» відхилено: {res.Error}");
        return res;
    }

    private async Task<Result> TrySetStatusByStaffAsync(long staffId, long vehicleId, string target, string? reason)
    {
        reason = reason?.Trim();
        if (target != "available" && target != "unavailable")
            return Result.Fail("Оператор може лише вивести транспорт з обігу або повернути його в обіг.");
        if (target == "unavailable" && (string.IsNullOrEmpty(reason) || reason.Length < 5))
            return Result.Fail("Вкажіть причину виведення з обігу (мінімум 5 символів).");
        if (reason != null && reason.Length > 255) return Result.Fail("Причина занадто довга (до 255 символів).");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var v = await BookingService.LockVehicleAsync(_db, vehicleId);
        if (v == null) return Result.Fail("Транспорт не знайдено.");
        if (v.Status == "in_use" || v.Status == "reserved")
            return Result.Fail("Транспорт у поїздці або заброньований: спершу завершіть поїздку чи скасуйте бронювання.");
        if (v.Status == "maintenance") return Result.Fail("Транспорт на обслуговуванні — його статус змінює технік.");
        if (v.Status == target) return Result.Fail("Транспорт уже має цей статус.");
        if (target == "available" && StartBlockReason(v) is { } why)
            return Result.Fail("Повернути в обіг неможливо: " + LowerFirst(why));

        var old = v.Status;
        v.Status = target;
        _audit.Add(staffId, "vehicle.status_changed", "VEHICLE", v.VehicleId,
            $"Оператор змінив статус {v.RegistrationNumber}: {old} → {target}." + (string.IsNullOrEmpty(reason) ? "" : " Причина: " + reason));
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }

    // ---------- Адміністрування (UC-12) ----------

    public async Task<VehicleFormViewModel?> GetFormAsync(long id)
    {
        var v = await GetAsync(id);
        return v == null ? null : new VehicleFormViewModel
        {
            VehicleId = v.VehicleId, TypeId = v.TypeId, RegistrationNumber = v.RegistrationNumber, Status = v.Status,
            Latitude = v.Latitude, Longitude = v.Longitude, BatteryLevel = v.BatteryLevel, TechnicalCondition = v.TechnicalCondition
        };
    }

    private async Task<bool> HasActiveUseAsync(long vehicleId)
    {
        var now = Clock.Now;
        return await _db.Bookings.AnyAsync(b => b.VehicleId == vehicleId && b.Status == "active" && b.ExpirationTime > now)
            || await _db.Trips.AnyAsync(t => t.Status == "active" && t.Booking.VehicleId == vehicleId);
    }

    public async Task<Result<Vehicle>> SaveAsync(VehicleFormViewModel m, long adminId)
    {
        var res = await TrySaveAsync(m, adminId);
        if (!res.Ok) await _audit.LogFailureAsync(adminId, m.VehicleId == null ? "vehicle.create" : "vehicle.update", "VEHICLE", m.VehicleId, "Збереження транспорту відхилено: " + res.Error);
        return res;
    }

    private async Task<Result<Vehicle>> TrySaveAsync(VehicleFormViewModel m, long adminId)
    {
        var type = await _db.VehicleTypes.FirstOrDefaultAsync(t => t.TypeId == m.TypeId);
        if (type == null) return Result<Vehicle>.Fail("Оберіть коректний тип транспорту.");
        if (!St.Vehicle.Contains(m.Status)) return Result<Vehicle>.Fail("Недопустимий статус.");
        if (!St.Condition.Contains(m.TechnicalCondition)) return Result<Vehicle>.Fail("Недопустимий технічний стан.");
        if (m.Latitude.HasValue != m.Longitude.HasValue) return Result<Vehicle>.Fail("Координати мають бути задані разом або обидві порожні.");
        var reg = m.RegistrationNumber.Trim();
        if (await _db.Vehicles.AnyAsync(v => v.RegistrationNumber == reg && v.VehicleId != m.VehicleId))
            return Result<Vehicle>.Fail("Транспорт із таким реєстраційним номером уже існує.");
        bool electric = Ui.IsElectric(type.TypeName);
        if (electric && !m.BatteryLevel.HasValue) return Result<Vehicle>.Fail("Для електротранспорту вкажіть рівень заряду.");
        byte? battery = electric ? (byte)m.BatteryLevel!.Value : null;

        // Узгодженість: статуси «У поїздці», «Заброньований», «Обслуговування» виставляє лише система (поїздка, бронь, запис ТО).
        bool systemStatus = m.Status is "in_use" or "reserved" or "maintenance";
        if (systemStatus && (m.VehicleId == null || await _db.Vehicles.AnyAsync(x => x.VehicleId == m.VehicleId && x.Status != m.Status)))
            return Result<Vehicle>.Fail("Статуси «У поїздці», «Заброньований» та «Обслуговування» встановлюються автоматично (поїздкою, бронюванням, записом ТО) і вручну не задаються.");
        if (m.Status == "available")
        {
            if (!m.Latitude.HasValue) return Result<Vehicle>.Fail("Для доступного транспорту вкажіть координати.");
            var probe = new Vehicle { BatteryLevel = battery, TechnicalCondition = m.TechnicalCondition, Latitude = m.Latitude, Longitude = m.Longitude };
            if (IdleStatus(probe) != "available")
                return Result<Vehicle>.Fail("Статус «Доступний» неможливий: транспорт несправний, потребує перевірки чи має критично низький заряд.");
        }

        Vehicle v;
        bool isNew = m.VehicleId == null;
        if (isNew)
        {
            v = new Vehicle();
            _db.Vehicles.Add(v);
        }
        else
        {
            v = await _db.Vehicles.FirstOrDefaultAsync(x => x.VehicleId == m.VehicleId) ?? null!;
            if (v == null) return Result<Vehicle>.Fail("Транспорт не знайдено.");
            if (v.Status != m.Status && v.Status == "maintenance")
                return Result<Vehicle>.Fail("Транспорт на обслуговуванні — його статус змінює працівник ТО.");
            if (v.Status != m.Status && await HasActiveUseAsync(v.VehicleId))
                return Result<Vehicle>.Fail("Не можна вручну змінити статус: транспорт має активне бронювання або поїздку.");
        }

        var oldStatus = v.Status;
        bool coordsChanged = v.Latitude != m.Latitude || v.Longitude != m.Longitude;
        v.TypeId = type.TypeId;
        v.RegistrationNumber = reg;
        v.Status = m.Status;
        v.Latitude = m.Latitude;
        v.Longitude = m.Longitude;
        v.BatteryLevel = battery;
        v.TechnicalCondition = m.TechnicalCondition;
        if (coordsChanged && m.Latitude.HasValue) v.LocationUpdatedAt = Clock.Now;

        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result<Vehicle>.Fail("Не вдалося зберегти: дані порушують обмеження бази даних."); }

        if (isNew) await _audit.LogAsync(adminId, "vehicle.created", "VEHICLE", v.VehicleId, $"Додано транспорт {v.RegistrationNumber}.");
        else
        {
            await _audit.LogAsync(adminId, "vehicle.updated", "VEHICLE", v.VehicleId, $"Оновлено транспорт {v.RegistrationNumber}.");
            if (oldStatus != v.Status)
                await _audit.LogAsync(adminId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: {oldStatus} → {v.Status}.");
        }
        return Result<Vehicle>.Success(v);
    }

    public async Task<Result> DeleteAsync(long id, long adminId)
    {
        var res = await TryDeleteAsync(id, adminId);
        if (!res.Ok) await _audit.LogFailureAsync(adminId, "vehicle.delete", "VEHICLE", id, "Видалення транспорту відхилено: " + res.Error);
        return res;
    }

    private async Task<Result> TryDeleteAsync(long id, long adminId)
    {
        var v = await _db.Vehicles.FirstOrDefaultAsync(x => x.VehicleId == id);
        if (v == null) return Result.Fail("Транспорт не знайдено.");
        if (await _db.Bookings.AnyAsync(b => b.VehicleId == id) || await _db.Maintenances.AnyAsync(m => m.VehicleId == id))
            return Result.Fail("Видалення неможливе: за цим транспортом є історичні бронювання, поїздки або записи обслуговування. Змініть статус на «Недоступний».");
        _db.Vehicles.Remove(v);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result.Fail("Видалення неможливе через зв’язані записи."); }
        await _audit.LogAsync(adminId, "vehicle.deleted", "VEHICLE", id, $"Видалено транспорт {v.RegistrationNumber}.");
        return Result.Success();
    }

    // ---------- Типи транспорту ----------

    public async Task<Result> SaveTypeAsync(VehicleTypeFormViewModel m, long adminId)
    {
        var name = m.TypeName.Trim();
        if (await _db.VehicleTypes.AnyAsync(t => t.TypeName == name && t.TypeId != m.TypeId))
            return Result.Fail("Тип із такою назвою вже існує.");
        VehicleType t;
        if (m.TypeId == null) { t = new VehicleType(); _db.VehicleTypes.Add(t); }
        else
        {
            t = await _db.VehicleTypes.FirstOrDefaultAsync(x => x.TypeId == m.TypeId) ?? null!;
            if (t == null) return Result.Fail("Тип не знайдено.");
        }
        t.TypeName = name;
        t.Description = string.IsNullOrWhiteSpace(m.Description) ? null : m.Description.Trim();
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, m.TypeId == null ? "vehicle_type.created" : "vehicle_type.updated", "VEHICLE_TYPE", t.TypeId, $"Тип транспорту «{t.TypeName}».");
        return Result.Success();
    }
}
