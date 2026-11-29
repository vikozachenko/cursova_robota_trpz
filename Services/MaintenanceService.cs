using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>UC-18/19/20: технічне обслуговування та узгодження статусу транспорту з результатом робіт.</summary>
public class MaintenanceService
{
    private readonly MicroMobilityContext _db;
    private readonly VehicleService _vehicles;
    private readonly AuditService _audit;
    public MaintenanceService(MicroMobilityContext db, VehicleService vehicles, AuditService audit) { _db = db; _vehicles = vehicles; _audit = audit; }

    public Task<List<Maintenance>> ListAsync(string? status = null, long? vehicleId = null)
    {
        var q = _db.Maintenances.AsNoTracking().Include(m => m.Vehicle).ThenInclude(v => v.VehicleType).Include(m => m.User).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(m => m.Status == status);
        if (vehicleId.HasValue) q = q.Where(m => m.VehicleId == vehicleId.Value);
        return q.OrderByDescending(m => m.MaintenanceDate).Take(300).ToListAsync();
    }

    public Task<Maintenance?> GetAsync(long id) =>
        _db.Maintenances.AsNoTracking().Include(m => m.Vehicle).ThenInclude(v => v.VehicleType).Include(m => m.User)
            .FirstOrDefaultAsync(m => m.MaintenanceId == id);

    /// <summary>Транспорт, який потребує уваги: несправний, потребує перевірки, низький заряд або на обслуговуванні.</summary>
    public async Task<List<Vehicle>> NeedsAttentionAsync()
    {
        var low = (byte)_vehicles.LowBatteryThreshold;
        return await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType)
            .Where(v => v.TechnicalCondition != "good" || (v.BatteryLevel != null && v.BatteryLevel < low))
            .OrderBy(v => v.BatteryLevel).ThenBy(v => v.RegistrationNumber).ToListAsync();
    }

    private async Task<bool> IsTechnicianAsync(long userId) =>
        await _db.Users.AnyAsync(u => u.UserId == userId && u.AccountStatus == "active" && u.Role.RoleName == RoleNames.Technician);

    public async Task<Result<Maintenance>> CreateAsync(long technicianId, MaintenanceFormViewModel m)
    {
        var res = await TryCreateAsync(technicianId, m);
        if (!res.Ok) await _audit.LogFailureAsync(technicianId, "maintenance.create", "VEHICLE", m.VehicleId, "Створення запису обслуговування відхилено: " + res.Error);
        return res;
    }

    private Task<bool> HasInProgressAsync(long vehicleId, long? exceptId = null) =>
        _db.Maintenances.AnyAsync(x => x.VehicleId == vehicleId && x.Status == "in_progress" && x.MaintenanceId != exceptId);

    private async Task<Result<Maintenance>> TryCreateAsync(long technicianId, MaintenanceFormViewModel m)
    {
        if (!await IsTechnicianAsync(technicianId)) return Result<Maintenance>.Fail("Записи про обслуговування створює лише працівник технічного обслуговування.");
        if (!St.WorkType.Contains(m.WorkType)) return Result<Maintenance>.Fail("Недопустимий тип робіт.");
        if (!St.Maint.Contains(m.Status)) return Result<Maintenance>.Fail("Недопустимий статус.");
        if (m.Status is "completed" or "cancelled") return Result<Maintenance>.Fail("Новий запис не можна створити одразу завершеним чи скасованим: створіть його як «заплановано» або «у роботі».");
        if (string.IsNullOrWhiteSpace(m.ProblemDescription)) return Result<Maintenance>.Fail("Опишіть проблему або мету обслуговування.");
        if (AfterWorkError(m) is { } afterErr) return Result<Maintenance>.Fail(afterErr);

        await using var tx = await _db.Database.BeginTransactionAsync();
        var v = await BookingService.LockVehicleAsync(_db, m.VehicleId ?? 0);
        if (v == null) return Result<Maintenance>.Fail("Транспорт не знайдено.");
        if (m.WorkType == "charging" && v.BatteryLevel == null)
            return Result<Maintenance>.Fail("Для транспорту без акумулятора (велосипед) заряджання не виконується.");
        if (m.Status == "in_progress" && (v.Status == "in_use" || v.Status == "reserved"))
            return Result<Maintenance>.Fail("Транспорт зараз заброньований або в поїздці — розпочати обслуговування неможливо.");
        // Один транспорт — одне обслуговування «У роботі» (інакше після завершення першого він би помилково став доступним).
        if (m.Status == "in_progress" && await HasInProgressAsync(v.VehicleId))
            return Result<Maintenance>.Fail("Для цього транспорту вже є обслуговування «У роботі». Завершіть або скасуйте його.");

        var rec = new Maintenance
        {
            VehicleId = v.VehicleId, UserId = technicianId, WorkType = m.WorkType, MaintenanceDate = Clock.Now,
            ProblemDescription = Clean(m.ProblemDescription), WorkDescription = Clean(m.WorkDescription), Result = Clean(m.Result), Status = m.Status
        };
        _db.Maintenances.Add(rec);
        var old = v.Status;
        if (m.Status == "in_progress") v.Status = "maintenance";
        await _db.SaveChangesAsync();
        _audit.Add(technicianId, "maintenance.created", "MAINTENANCE", rec.MaintenanceId, $"Запис обслуговування ({m.WorkType}) для {v.RegistrationNumber}, статус {m.Status}.");
        if (old != v.Status) _audit.Add(technicianId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: {old} → {v.Status}.");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result<Maintenance>.Success(rec);
    }

    public async Task<Result> UpdateAsync(long technicianId, MaintenanceFormViewModel m)
    {
        var res = await TryUpdateAsync(technicianId, m);
        if (!res.Ok) await _audit.LogFailureAsync(technicianId, "maintenance.update", "MAINTENANCE", m.MaintenanceId, "Оновлення обслуговування відхилено: " + res.Error);
        return res;
    }

    private async Task<Result> TryUpdateAsync(long technicianId, MaintenanceFormViewModel m)
    {
        if (!await IsTechnicianAsync(technicianId)) return Result.Fail("Недостатньо прав.");
        if (!St.Maint.Contains(m.Status)) return Result.Fail("Недопустимий статус.");
        var rec = await _db.Maintenances.FirstOrDefaultAsync(x => x.MaintenanceId == m.MaintenanceId);
        if (rec == null) return Result.Fail("Запис не знайдено.");
        if (rec.Status is "completed" or "cancelled") return Result.Fail("Завершений або скасований запис змінювати не можна.");
        if (AfterWorkError(m) is { } afterErr) return Result.Fail(afterErr);

        await using var tx = await _db.Database.BeginTransactionAsync();
        var v = await BookingService.LockVehicleAsync(_db, rec.VehicleId);
        if (v == null) return Result.Fail("Транспорт не знайдено.");
        var oldStatus = v.Status;

        rec.ProblemDescription = Clean(m.ProblemDescription) ?? rec.ProblemDescription;
        rec.WorkDescription = Clean(m.WorkDescription) ?? rec.WorkDescription;
        rec.Result = Clean(m.Result) ?? rec.Result;
        rec.Status = m.Status;
        if (St.WorkType.Contains(m.WorkType)) rec.WorkType = m.WorkType; // тип робіт можна змінити, поки запис відкритий
        if (rec.WorkType == "charging" && v.BatteryLevel == null)
            return Result.Fail("Для транспорту без акумулятора (велосипед) заряджання не виконується.");

        if (m.Status == "in_progress")
        {
            if (v.Status is "in_use" or "reserved") return Result.Fail("Транспорт зараз заброньований або в поїздці.");
            if (await HasInProgressAsync(v.VehicleId, rec.MaintenanceId))
                return Result.Fail("Для цього транспорту вже є інше обслуговування «У роботі».");
            v.Status = "maintenance";
        }
        else if (m.Status == "completed")
        {
            // N01: поки транспорт заброньований або в поїздці, зміни його статусу/стану ззовні ламають бронь чи поїздку.
            if (v.Status is "in_use" or "reserved")
                return Result.Fail("Транспорт зараз заброньований або в поїздці — завершити обслуговування неможливо. Дочекайтесь завершення поїздки або скасування броні.");
            if (string.IsNullOrWhiteSpace(rec.WorkDescription)) return Result.Fail("Для завершення опишіть виконані роботи.");
            if (string.IsNullOrWhiteSpace(rec.Result)) return Result.Fail("Для завершення вкажіть результат.");
            if (!string.IsNullOrEmpty(m.NewCondition))
            {
                if (!St.Condition.Contains(m.NewCondition)) return Result.Fail("Недопустимий технічний стан.");
                v.TechnicalCondition = m.NewCondition;
            }
            if (m.NewBattery.HasValue)
            {
                // Для транспорту без акумулятора (велосипед) значення заряду просто ігнорується.
                if (v.BatteryLevel != null) v.BatteryLevel = (byte)Math.Clamp(m.NewBattery.Value, 0, 100);
            }
            else if (rec.WorkType == "charging" && v.BatteryLevel != null)
                return Result.Fail("Після заряджання вкажіть новий рівень заряду.");

            if (await HasInProgressAsync(v.VehicleId, rec.MaintenanceId))
                v.Status = "maintenance"; // є інші незавершені роботи — транспорт лишається на обслуговуванні
            else
            {
                var target = m.NewVehicleStatus;
                if (string.IsNullOrEmpty(target) || target == "maintenance") target = _vehicles.IdleStatus(v);
                if (target is "in_use" or "reserved") return Result.Fail("Недопустимий статус транспорту після робіт.");
                if (target == "available" && _vehicles.StartBlockReason(v) is { } why)
                    return Result.Fail("Статус «Доступний» неможливий: " + VehicleService.LowerFirst(why) + " Усуньте причину або оберіть «Недоступний».");
                if (!St.Vehicle.Contains(target)) return Result.Fail("Недопустимий статус транспорту.");
                v.Status = target;
            }
        }
        else if (m.Status == "cancelled")
        {
            var othersInProgress = await HasInProgressAsync(v.VehicleId, rec.MaintenanceId);
            if (v.Status == "maintenance" && !othersInProgress) v.Status = _vehicles.IdleStatus(v);
        }

        await _db.SaveChangesAsync();
        _audit.Add(technicianId, "maintenance.updated", "MAINTENANCE", rec.MaintenanceId, $"Обслуговування #{rec.MaintenanceId}: статус {rec.Status}.");
        if (oldStatus != v.Status) _audit.Add(technicianId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: {oldStatus} → {v.Status} (результат робіт).");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }

    /// <summary>M10: стан, заряд і статус «після робіт» застосовуються лише під час завершення — інакше чесно про це кажемо.</summary>
    private static string? AfterWorkError(MaintenanceFormViewModel m)
    {
        bool filled = !string.IsNullOrEmpty(m.NewCondition) || m.NewBattery.HasValue || !string.IsNullOrEmpty(m.NewVehicleStatus);
        return filled && m.Status != "completed"
            ? "Стан, заряд і статус транспорту після робіт застосовуються лише разом зі статусом «Завершено». Очистіть ці поля або завершіть запис."
            : null;
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
