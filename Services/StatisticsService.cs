using MicroMobility.Web.Data;
using MicroMobility.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Services;

public class LabelCount { public string Label { get; set; } = ""; public int Count { get; set; } public decimal Amount { get; set; } }

public class StatsResult
{
    public DateTime FromLocal { get; set; }
    public DateTime ToLocal { get; set; }
    public bool AllTime { get; set; }
    public int Users { get; set; }
    public int Vehicles { get; set; }
    public int AvailableVehicles { get; set; }
    public int ActiveBookings { get; set; }
    public int ActiveTrips { get; set; }
    public int TripsInPeriod { get; set; }
    public int CompletedTrips { get; set; }
    public int ActiveTripsInPeriod { get; set; }
    public decimal Revenue { get; set; }
    public int SuccessfulPayments { get; set; }
    public int FailedPayments { get; set; }
    public int LowBattery { get; set; }
    public int Faulty { get; set; }
    public int MaintenanceInPeriod { get; set; }
    public int MaintenanceInProgress { get; set; }
    public List<LabelCount> VehiclesByType { get; set; } = new();
    public List<LabelCount> VehiclesByStatus { get; set; } = new();
    public List<LabelCount> VehiclesByCondition { get; set; } = new();
    public List<LabelCount> BatteryLevels { get; set; } = new();
    public List<LabelCount> PopularStartZones { get; set; } = new();
    public List<LabelCount> PopularEndZones { get; set; } = new();
    public List<LabelCount> TripsPerDay { get; set; } = new();
    public List<LabelCount> RevenuePerDay { get; set; } = new();
    public List<LabelCount> TopVehicles { get; set; } = new();
    public List<LabelCount> MaintenanceByType { get; set; } = new();
}

/// <summary>UC-17: статистика та звіти. Доходи рахуються лише за успішними платежами.</summary>
public class StatisticsService
{
    private readonly MicroMobilityContext _db;
    private readonly VehicleService _vehicles;
    public StatisticsService(MicroMobilityContext db, VehicleService vehicles) { _db = db; _vehicles = vehicles; }

    public async Task<StatsResult> GetAsync(DateTime? fromLocal, DateTime? toLocal)
    {
        var s = new StatsResult { AllTime = fromLocal == null && toLocal == null };
        var nowUtc = Clock.Now;
        var fromUtc = fromLocal == null ? new DateTime(2000, 1, 1) : Ui.ToUtc(fromLocal.Value.Date);
        var toUtc = toLocal == null ? new DateTime(2100, 1, 1) : Ui.ToUtc(toLocal.Value.Date.AddDays(1));
        s.FromLocal = fromLocal?.Date ?? DateTime.MinValue;
        s.ToLocal = toLocal?.Date ?? Ui.ToLocal(nowUtc).Date;

        s.Users = await _db.Users.CountAsync();
        s.Vehicles = await _db.Vehicles.CountAsync();
        s.AvailableVehicles = await _db.Vehicles.CountAsync(v => v.Status == "available");
        s.ActiveBookings = await _db.Bookings.CountAsync(b => b.Status == "active" && b.ExpirationTime > nowUtc);
        s.ActiveTrips = await _db.Trips.CountAsync(t => t.Status == "active");
        var low = (byte)_vehicles.LowBatteryThreshold;
        s.LowBattery = await _db.Vehicles.CountAsync(v => v.BatteryLevel != null && v.BatteryLevel < low);
        s.Faulty = await _db.Vehicles.CountAsync(v => v.TechnicalCondition == "faulty");
        s.MaintenanceInProgress = await _db.Maintenances.CountAsync(m => m.Status == "in_progress");

        var vehicles = await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType).ToListAsync();
        s.VehiclesByType = vehicles.GroupBy(v => v.VehicleType.TypeName).Select(g => new LabelCount { Label = g.Key, Count = g.Count() }).ToList();
        s.VehiclesByStatus = vehicles.GroupBy(v => v.Status).Select(g => new LabelCount { Label = Ui.Label("vehicle", g.Key), Count = g.Count() }).ToList();
        s.VehiclesByCondition = vehicles.GroupBy(v => v.TechnicalCondition).Select(g => new LabelCount { Label = Ui.Label("cond", g.Key), Count = g.Count() }).ToList();

        var electric = vehicles.Where(v => v.BatteryLevel != null).ToList();
        s.BatteryLevels = new List<LabelCount>
        {
            new() { Label = "0–19%", Count = electric.Count(v => v.BatteryLevel < 20) },
            new() { Label = "20–49%", Count = electric.Count(v => v.BatteryLevel >= 20 && v.BatteryLevel < 50) },
            new() { Label = "50–79%", Count = electric.Count(v => v.BatteryLevel >= 50 && v.BatteryLevel < 80) },
            new() { Label = "80–100%", Count = electric.Count(v => v.BatteryLevel >= 80) }
        };

        var trips = await _db.Trips.AsNoTracking().Include(t => t.Booking).ThenInclude(b => b.Vehicle).Include(t => t.StartZone).Include(t => t.EndZone)
            .Where(t => t.StartTime >= fromUtc && t.StartTime < toUtc).ToListAsync();
        s.TripsInPeriod = trips.Count;
        s.CompletedTrips = trips.Count(t => t.Status == "completed");
        s.ActiveTripsInPeriod = trips.Count(t => t.Status == "active");
        s.PopularStartZones = trips.GroupBy(t => t.StartZone.ZoneName).Select(g => new LabelCount { Label = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).ToList();
        s.PopularEndZones = trips.Where(t => t.EndZone != null).GroupBy(t => t.EndZone!.ZoneName).Select(g => new LabelCount { Label = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).ToList();
        s.TripsPerDay = trips.GroupBy(t => Ui.ToLocal(t.StartTime).Date).OrderBy(g => g.Key)
            .Select(g => new LabelCount { Label = g.Key.ToString("dd.MM"), Count = g.Count() }).ToList();
        s.TopVehicles = trips.GroupBy(t => t.Booking.Vehicle.RegistrationNumber)
            .Select(g => new LabelCount { Label = g.Key, Count = g.Count(), Amount = g.Where(t => t.EndTime != null).Sum(t => (decimal)(t.EndTime!.Value - t.StartTime).TotalMinutes) })
            .OrderByDescending(x => x.Count).ThenByDescending(x => x.Amount).Take(8).ToList();

        var payments = await _db.Payments.AsNoTracking().Where(p => p.PaymentDate >= fromUtc && p.PaymentDate < toUtc).ToListAsync();
        var ok = payments.Where(p => p.PaymentStatus == "successful").ToList();
        s.Revenue = ok.Sum(p => p.Amount);
        s.SuccessfulPayments = ok.Count;
        s.FailedPayments = payments.Count(p => p.PaymentStatus == "failed");
        s.RevenuePerDay = ok.GroupBy(p => Ui.ToLocal(p.PaymentDate).Date).OrderBy(g => g.Key)
            .Select(g => new LabelCount { Label = g.Key.ToString("dd.MM"), Count = g.Count(), Amount = g.Sum(p => p.Amount) }).ToList();

        var maint = await _db.Maintenances.AsNoTracking().Where(m => m.MaintenanceDate >= fromUtc && m.MaintenanceDate < toUtc).ToListAsync();
        s.MaintenanceInPeriod = maint.Count;
        s.MaintenanceByType = maint.GroupBy(m => m.WorkType).Select(g => new LabelCount { Label = Ui.Label("work", g.Key), Count = g.Count() }).ToList();
        return s;
    }
}
