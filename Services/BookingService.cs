using System.Data;
using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>UC-05/06: створення, скасування та спливання бронювань. Критичні операції виконуються в транзакції з блокуванням рядка транспорту (SELECT … FOR UPDATE).</summary>
public class BookingService
{
    private readonly MicroMobilityContext _db;
    private readonly VehicleService _vehicles;
    private readonly AuditService _audit;
    private readonly AppSettings _cfg;
    private readonly ZoneService _zones;

    public BookingService(MicroMobilityContext db, VehicleService vehicles, AuditService audit, IOptions<AppSettings> cfg, ZoneService zones)
    { _zones = zones; _db = db; _vehicles = vehicles; _audit = audit; _cfg = cfg.Value; }

    /// <summary>Блокує рядок транспорту до кінця транзакції й повертає свіжі значення.</summary>
    public static async Task<Vehicle?> LockVehicleAsync(MicroMobilityContext db, long vehicleId)
    {
        var list = await db.Vehicles.FromSqlInterpolated($"SELECT * FROM VEHICLE WHERE vehicle_id = {vehicleId} FOR UPDATE").ToListAsync();
        var v = list.FirstOrDefault();
        if (v != null) await db.Entry(v).ReloadAsync();
        return v;
    }

    public async Task<Result<Booking>> CreateAsync(long userId, long vehicleId)
    {
        var result = await TryCreateAsync(userId, vehicleId);
        if (!result.Ok)
            await _audit.LogFailureAsync(userId, "booking.create", "VEHICLE", vehicleId, "Бронювання відхилено: " + result.Error);
        return result;
    }

    private async Task<Result<Booking>> TryCreateAsync(long userId, long vehicleId)
    {
        // Зона перевіряється до початку транзакції (читання меж із кешу/окремого запиту): бронювати можна лише транспорт, з якого можна розпочати поїздку.
        var pre = await _db.Vehicles.AsNoTracking().FirstOrDefaultAsync(x => x.VehicleId == vehicleId);
        if (pre?.Latitude != null && pre.Longitude != null)
        {
            var zone = await _zones.ResolveStartAsync((double)pre.Latitude.Value, (double)pre.Longitude.Value);
            if (!zone.Ok) return Result<Booking>.Fail(zone.Error!);
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        // Блокуємо рядок КОРИСТУВАЧА: паралельні запити одного клієнта виконуються по черзі,
        // тому перевірка «вже є активна бронь» більше не пропускає дубль (порядок блокувань завжди: користувач → транспорт).
        var user = (await _db.Users.FromSqlInterpolated($"SELECT * FROM `USER` WHERE user_id = {userId} FOR UPDATE").AsNoTracking().ToListAsync()).FirstOrDefault();
        if (user == null || user.AccountStatus != "active")
            return Result<Booking>.Fail("Обліковий запис неактивний.");

        var v = await LockVehicleAsync(_db, vehicleId);
        if (v == null) return Result<Booking>.Fail("Транспорт не знайдено.");

        var block = _vehicles.BookingBlockReason(v);
        if (block != null) return Result<Booking>.Fail(block);

        var now = Clock.Now;
        if (await _db.Bookings.AnyAsync(b => b.VehicleId == vehicleId && b.Status == "active" && b.ExpirationTime > now))
            return Result<Booking>.Fail("На цей транспорт уже є активне бронювання.");
        if (await _db.Trips.AnyAsync(t => t.Status == "active" && t.Booking.VehicleId == vehicleId))
            return Result<Booking>.Fail("Транспорт використовується в активній поїздці.");
        if (await _db.Bookings.AnyAsync(b => b.UserId == userId && b.Status == "active" && b.ExpirationTime > now))
            return Result<Booking>.Fail("У вас уже є активне бронювання. Скасуйте його або розпочніть поїздку.");
        if (await _db.Trips.AnyAsync(t => t.Status == "active" && t.Booking.UserId == userId))
            return Result<Booking>.Fail("У вас уже є активна поїздка. Завершіть її перед новим бронюванням.");

        var booking = new Booking
        {
            UserId = userId, VehicleId = vehicleId, CreationDate = now, StartTime = now,
            ExpirationTime = now.AddMinutes(_cfg.BookingMinutes), Status = "active"
        };
        _db.Bookings.Add(booking);
        v.Status = "reserved";
        await _db.SaveChangesAsync();
        _audit.Add(userId, "booking.created", "BOOKING", booking.BookingId, $"Створено бронювання транспорту {v.RegistrationNumber} на {_cfg.BookingMinutes} хв.");
        _audit.Add(userId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: available → reserved.");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result<Booking>.Success(booking);
    }

    public async Task<Result> CancelAsync(long userId, long bookingId)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var owned = await _db.Bookings.AsNoTracking().Where(b => b.BookingId == bookingId && b.UserId == userId)
            .Select(b => new { b.VehicleId }).FirstOrDefaultAsync();
        if (owned == null) return Result.Fail("Бронювання не знайдено.");

        var v = await LockVehicleAsync(_db, owned.VehicleId);
        var booking = await _db.Bookings.Include(b => b.Trip).FirstAsync(b => b.BookingId == bookingId);
        if (booking.Trip != null || booking.Status == "converted") return Result.Fail("Поїздку вже розпочато — бронювання скасувати неможливо.");
        if (booking.Status != "active") return Result.Fail("Скасувати можна лише активне бронювання.");

        booking.Status = "cancelled";
        if (v != null && v.Status == "reserved") v.Status = _vehicles.IdleStatus(v);
        _audit.Add(userId, "booking.cancelled", "BOOKING", bookingId, "Бронювання скасовано користувачем.");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }

    /// <summary>UC-15: оператор скасовує чуже активне бронювання з причиною.</summary>
    public async Task<Result> CancelByStaffAsync(long staffId, long bookingId, string? reason)
    {
        var res = await TryCancelByStaffAsync(staffId, bookingId, reason);
        if (!res.Ok) await _audit.LogFailureAsync(staffId, "booking.cancel_by_staff", "BOOKING", bookingId, "Скасування бронювання відхилено: " + res.Error);
        return res;
    }

    private async Task<Result> TryCancelByStaffAsync(long staffId, long bookingId, string? reason)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length < 5) return Result.Fail("Вкажіть причину скасування (мінімум 5 символів).");
        if (reason.Length > 255) return Result.Fail("Причина занадто довга (до 255 символів).");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var info = await _db.Bookings.AsNoTracking().Where(b => b.BookingId == bookingId).Select(b => new { b.VehicleId }).FirstOrDefaultAsync();
        if (info == null) return Result.Fail("Бронювання не знайдено.");

        var v = await LockVehicleAsync(_db, info.VehicleId);
        var booking = await _db.Bookings.Include(b => b.Trip).FirstAsync(b => b.BookingId == bookingId);
        if (booking.Trip != null || booking.Status == "converted") return Result.Fail("Поїздку вже розпочато — скасувати бронювання неможливо.");
        if (booking.Status != "active") return Result.Fail("Скасувати можна лише активне бронювання.");

        booking.Status = "cancelled";
        booking.CancelledByUserId = staffId;
        booking.CancelReason = reason;
        if (v != null && v.Status == "reserved") v.Status = _vehicles.IdleStatus(v);
        _audit.Add(staffId, "booking.cancelled_by_staff", "BOOKING", bookingId, $"Оператор скасував бронювання користувача #{booking.UserId}. Причина: {reason}");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success();
    }

    /// <summary>Переводить прострочені активні бронювання в «expired» і повертає транспорт у вільний стан.</summary>
    public async Task<int> ExpireDueAsync()
    {
        var now = Clock.Now;
        var ids = await _db.Bookings.AsNoTracking()
            .Where(b => b.Status == "active" && b.ExpirationTime <= now && b.Trip == null)
            .Select(b => new { b.BookingId, b.VehicleId }).ToListAsync();
        int count = 0;
        foreach (var item in ids)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var v = await LockVehicleAsync(_db, item.VehicleId);
            var b = await _db.Bookings.Include(x => x.Trip).FirstOrDefaultAsync(x => x.BookingId == item.BookingId);
            if (b != null) await _db.Entry(b).ReloadAsync();
            if (b == null || b.Status != "active" || b.Trip != null) { await tx.RollbackAsync(); continue; }
            b.Status = "expired";
            if (v != null && v.Status == "reserved") v.Status = _vehicles.IdleStatus(v);
            _audit.Add(null, "booking.expired", "BOOKING", b.BookingId, "Строк дії бронювання минув.");
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            count++;
        }
        return count;
    }

    public Task<Booking?> ActiveForUserAsync(long userId)
    {
        var now = DateTime.UtcNow;
        return _db.Bookings.AsNoTracking().Include(b => b.Vehicle).ThenInclude(v => v.VehicleType)
            .Where(b => b.UserId == userId && b.Status == "active" && b.ExpirationTime > now)
            .OrderByDescending(b => b.CreationDate).FirstOrDefaultAsync();
    }

    public Task<List<Booking>> ListForUserAsync(long userId) =>
        _db.Bookings.AsNoTracking().Include(b => b.Vehicle).ThenInclude(v => v.VehicleType).Include(b => b.Trip)
            .Where(b => b.UserId == userId).OrderByDescending(b => b.CreationDate).ToListAsync();
}
