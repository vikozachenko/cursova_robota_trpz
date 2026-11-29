using System.Data;
using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.Policies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>UC-07/08: початок і завершення поїздки. Користувач і транспорт визначаються через BOOKING (у TRIP немає user_id/vehicle_id).</summary>
public class TripService
{
    private readonly MicroMobilityContext _db;
    private readonly ZoneService _zones;
    private readonly VehicleService _vehicles;
    private readonly AuditService _audit;
    private readonly AppSettings _cfg;

    public TripService(MicroMobilityContext db, ZoneService zones, VehicleService vehicles, AuditService audit, IOptions<AppSettings> cfg)
    { _db = db; _zones = zones; _vehicles = vehicles; _audit = audit; _cfg = cfg.Value; }

    public async Task<Result<Trip>> StartAsync(long userId, long bookingId, long tariffId)
    {
        var res = await TryStartAsync(userId, bookingId, tariffId);
        if (!res.Ok) await _audit.LogFailureAsync(userId, "trip.start", "BOOKING", bookingId, "Початок поїздки відхилено: " + res.Error);
        return res;
    }

    private async Task<Result<Trip>> TryStartAsync(long userId, long bookingId, long tariffId)
    {
        var info = await _db.Bookings.AsNoTracking().Where(b => b.BookingId == bookingId && b.UserId == userId)
            .Select(b => new { b.VehicleId }).FirstOrDefaultAsync();
        if (info == null) return Result<Trip>.Fail("Бронювання не знайдено.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var v = await BookingService.LockVehicleAsync(_db, info.VehicleId);
        if (v == null) return Result<Trip>.Fail("Транспорт не знайдено.");
        var booking = await _db.Bookings.Include(b => b.Trip).FirstAsync(b => b.BookingId == bookingId);
        var now = Clock.Now;

        if (booking.Trip != null || booking.Status == "converted") return Result<Trip>.Fail("За цим бронюванням поїздку вже розпочато.");
        if (booking.Status != "active") return Result<Trip>.Fail("Бронювання неактивне (скасоване або прострочене).");
        if (booking.ExpirationTime <= now) return Result<Trip>.Fail("Строк дії бронювання минув.");
        if (booking.StartTime > now) return Result<Trip>.Fail("Час початку бронювання ще не настав.");
        if (v.Status != "reserved") return Result<Trip>.Fail("Статус транспорту не відповідає бронюванню. Зверніться до оператора.");
        var unfit = _vehicles.StartBlockReason(v); // N02: стан/заряд могли змінитися вже після бронювання
        if (unfit != null) return Result<Trip>.Fail("Почати поїздку неможливо: " + unfit[..1].ToLowerInvariant() + unfit[1..] + " Скасуйте бронювання й оберіть інший транспорт.");
        if (await _db.Trips.AnyAsync(t => t.Status == "active" && t.Booking.UserId == userId))
            return Result<Trip>.Fail("У вас уже є активна поїздка.");

        var tariff = await _db.Tariffs.FirstOrDefaultAsync(t => t.TariffId == tariffId);
        if (tariff == null || !TariffService.IsValidNow(tariff, now)) return Result<Trip>.Fail("Обраний тариф недоступний.");

        var zone = await _zones.ResolveStartAsync((double)v.Latitude!.Value, (double)v.Longitude!.Value);
        if (!zone.Ok) return Result<Trip>.Fail(zone.Error!);

        var trip = new Trip
        {
            BookingId = booking.BookingId, TariffId = tariff.TariffId, StartZoneId = zone.Value!.ZoneId,
            StartTime = now, StartLatitude = v.Latitude.Value, StartLongitude = v.Longitude.Value, Status = "active"
        };
        _db.Trips.Add(trip);
        booking.Status = "converted";
        v.Status = "in_use";
        await _db.SaveChangesAsync();
        _audit.Add(userId, "trip.started", "TRIP", trip.TripId, $"Розпочато поїздку на {v.RegistrationNumber}, тариф «{tariff.TariffName}», зона «{zone.Value.Name}».");
        _audit.Add(userId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: reserved → in_use.");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result<Trip>.Success(trip);
    }

    public async Task<Result<Trip>> EndAsync(long userId, long tripId, double lat, double lon)
    {
        var res = await TryEndAsync(userId, tripId, lat, lon);
        if (!res.Ok) await _audit.LogFailureAsync(userId, "trip.end", "TRIP", tripId, "Завершення поїздки відхилено: " + res.Error);
        return res;
    }

    private async Task<Result<Trip>> TryEndAsync(long userId, long tripId, double lat, double lon)
    {
        if (lat is < -90 or > 90 || lon is < -180 or > 180) return Result<Trip>.Fail("Некоректні координати.");
        var info = await _db.Trips.AsNoTracking().Where(t => t.TripId == tripId && t.Booking.UserId == userId)
            .Select(t => new { t.Booking.VehicleId }).FirstOrDefaultAsync();
        if (info == null) return Result<Trip>.Fail("Поїздку не знайдено.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var v = await BookingService.LockVehicleAsync(_db, info.VehicleId);
        var trip = await _db.Trips.Include(t => t.Tariff).Include(t => t.Booking).FirstAsync(t => t.TripId == tripId);
        if (trip.Status != "active") return Result<Trip>.Fail("Цю поїздку вже завершено.");
        if (v == null) return Result<Trip>.Fail("Транспорт не знайдено.");

        var zone = await _zones.ResolveEndAsync(lat, lon);
        if (!zone.Ok) return Result<Trip>.Fail(zone.Error!);

        var end = Clock.Now;
        if (end <= trip.StartTime) end = trip.StartTime.AddSeconds(1);
        var (units, cost) = TariffService.Calculate(trip.Tariff, trip.StartTime, end);

        trip.EndTime = end;
        trip.EndLatitude = (decimal)Math.Round(lat, 6);
        trip.EndLongitude = (decimal)Math.Round(lon, 6);
        trip.EndZoneId = zone.Value!.ZoneId;
        trip.TotalCost = cost;
        trip.Status = "completed";

        v.Latitude = trip.EndLatitude;
        v.Longitude = trip.EndLongitude;
        v.LocationUpdatedAt = end;
        VehiclePolicies.For(v).AfterTrip(v, units, _cfg.BatteryDrainPerMinute);
        v.Status = _vehicles.IdleStatus(v);

        _audit.Add(userId, "trip.completed", "TRIP", trip.TripId, $"Поїздку завершено у зоні «{zone.Value.Name}»: {units} хв, {cost:0.00} ₴.");
        _audit.Add(userId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: in_use → {v.Status}.");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result<Trip>.Success(trip);
    }

    /// <summary>UC-15: оператор примусово завершує активну поїздку (клієнт не відповідає, транспорт зламано тощо). Позиція — остання відома позиція транспорту.</summary>
    public async Task<Result<Trip>> ForceEndAsync(long staffId, long tripId, string? reason)
    {
        var res = await TryForceEndAsync(staffId, tripId, reason);
        if (!res.Ok) await _audit.LogFailureAsync(staffId, "trip.force_end", "TRIP", tripId, "Примусове завершення відхилено: " + res.Error);
        return res;
    }

    private async Task<Result<Trip>> TryForceEndAsync(long staffId, long tripId, string? reason)
    {
        reason = reason?.Trim();
        if (string.IsNullOrEmpty(reason) || reason.Length < 5) return Result<Trip>.Fail("Вкажіть причину примусового завершення (мінімум 5 символів).");
        if (reason.Length > 255) return Result<Trip>.Fail("Причина занадто довга (до 255 символів).");
        var info = await _db.Trips.AsNoTracking().Where(t => t.TripId == tripId).Select(t => new { t.Booking.VehicleId }).FirstOrDefaultAsync();
        if (info == null) return Result<Trip>.Fail("Поїздку не знайдено.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var v = await BookingService.LockVehicleAsync(_db, info.VehicleId);
        var trip = await _db.Trips.Include(t => t.Tariff).Include(t => t.Booking).FirstAsync(t => t.TripId == tripId);
        if (trip.Status != "active") return Result<Trip>.Fail("Цю поїздку вже завершено.");
        if (v == null) return Result<Trip>.Fail("Транспорт не знайдено.");

        var lat = v.Latitude ?? trip.StartLatitude;
        var lon = v.Longitude ?? trip.StartLongitude;
        var inZones = await _zones.ContainingAsync((double)lat, (double)lon);
        var parking = inZones.Any(z => z.Type == "restricted") ? null : inZones.FirstOrDefault(z => z.Type == "parking");
        var endZone = parking ?? inZones.FirstOrDefault();

        var end = Clock.Now;
        if (end <= trip.StartTime) end = trip.StartTime.AddSeconds(1);
        var (units, cost) = TariffService.Calculate(trip.Tariff, trip.StartTime, end);

        trip.EndTime = end;
        trip.EndLatitude = lat;
        trip.EndLongitude = lon;
        trip.EndZoneId = endZone?.ZoneId;
        trip.TotalCost = cost;
        trip.Status = "completed";
        trip.EndedByUserId = staffId;
        trip.EndReason = reason;

        v.LocationUpdatedAt = end;
        VehiclePolicies.For(v).AfterTrip(v, units, _cfg.BatteryDrainPerMinute);
        // Якщо поїздку закрито поза зоною паркування, транспорт не повертаємо в обіг автоматично.
        v.Status = parking != null ? _vehicles.IdleStatus(v) : "unavailable";

        _audit.Add(staffId, "trip.force_ended", "TRIP", trip.TripId,
            $"Оператор примусово завершив поїздку (клієнт #{trip.Booking.UserId}): {units} хв, {cost:0.00} ₴. Причина: {reason}");
        _audit.Add(staffId, "vehicle.status_changed", "VEHICLE", v.VehicleId, $"Статус {v.RegistrationNumber}: in_use → {v.Status}.");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result<Trip>.Success(trip);
    }

    public Task<List<Trip>> ListForUserAsync(long userId) =>
        _db.Trips.AsNoTracking().Include(t => t.Booking).ThenInclude(b => b.Vehicle).ThenInclude(v => v.VehicleType)
            .Include(t => t.Tariff).Include(t => t.StartZone).Include(t => t.EndZone).Include(t => t.Payments)
            .Where(t => t.Booking.UserId == userId).OrderByDescending(t => t.StartTime).ToListAsync();

    public Task<Trip?> GetForUserAsync(long userId, long tripId) =>
        _db.Trips.AsNoTracking().Include(t => t.Booking).ThenInclude(b => b.Vehicle).ThenInclude(v => v.VehicleType)
            .Include(t => t.Tariff).Include(t => t.StartZone).Include(t => t.EndZone).Include(t => t.Payments)
            .FirstOrDefaultAsync(t => t.TripId == tripId && t.Booking.UserId == userId);

    public Task<Trip?> ActiveForUserAsync(long userId) =>
        _db.Trips.AsNoTracking().Include(t => t.Booking).ThenInclude(b => b.Vehicle).ThenInclude(v => v.VehicleType)
            .Include(t => t.Tariff).Include(t => t.StartZone)
            .FirstOrDefaultAsync(t => t.Status == "active" && t.Booking.UserId == userId);
}
