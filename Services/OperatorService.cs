using MicroMobility.Web.Data;
using MicroMobility.Web.Models;
using MicroMobility.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Services;

public class SearchResults
{
    public string Query { get; set; } = "";
    public List<User> Users { get; set; } = new();
    public List<Vehicle> Vehicles { get; set; } = new();
    public List<Booking> Bookings { get; set; } = new();
    public List<Trip> Trips { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

/// <summary>UC-14/15/16: оперативний перегляд і пошук бронювань, поїздок, платежів (для оператора та адміністратора).</summary>
public class OperatorService
{
    private readonly MicroMobilityContext _db;
    private readonly VehicleService _vehicles;
    public OperatorService(MicroMobilityContext db, VehicleService vehicles) { _db = db; _vehicles = vehicles; }

    /// <summary>Запит виду «#12» — пошук за номером запису (так номери показані у списках).</summary>
    private static bool IsIdQuery(string s, out long id)
    {
        id = 0;
        return s.StartsWith('#') && long.TryParse(s[1..].Trim(), out id);
    }

    public async Task<List<Booking>> BookingsAsync(string? status, string? q)
    {
        var query = _db.Bookings.AsNoTracking().Include(b => b.CancelledBy).Include(b => b.User).Include(b => b.Vehicle).ThenInclude(v => v.VehicleType).Include(b => b.Trip).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(b => b.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            if (IsIdQuery(s, out var id)) query = query.Where(b => b.BookingId == id);
            else query = query.Where(b => b.Vehicle.RegistrationNumber.Contains(s) || b.User.Email.Contains(s) || b.User.LastName.Contains(s)
                || (b.User.FirstName + " " + b.User.LastName).Contains(s) || (b.User.LastName + " " + b.User.FirstName).Contains(s));
        }
        return await query.OrderByDescending(b => b.CreationDate).Take(300).ToListAsync();
    }

    public async Task<List<Trip>> TripsAsync(string? status, string? q)
    {
        var query = _db.Trips.AsNoTracking().Include(t => t.Booking).ThenInclude(b => b.User).Include(t => t.Booking).ThenInclude(b => b.Vehicle)
            .Include(t => t.Tariff).Include(t => t.StartZone).Include(t => t.EndZone).Include(t => t.EndedBy).Include(t => t.Payments).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(t => t.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            if (IsIdQuery(s, out var id)) query = query.Where(t => t.TripId == id);
            else query = query.Where(t => t.Booking.Vehicle.RegistrationNumber.Contains(s) || t.Booking.User.Email.Contains(s) || t.Booking.User.LastName.Contains(s)
                || (t.Booking.User.FirstName + " " + t.Booking.User.LastName).Contains(s) || (t.Booking.User.LastName + " " + t.Booking.User.FirstName).Contains(s));
        }
        return await query.OrderByDescending(t => t.StartTime).Take(300).ToListAsync();
    }

    public async Task<List<Payment>> PaymentsAsync(string? status, string? q)
    {
        var query = _db.Payments.AsNoTracking().Include(p => p.Trip).ThenInclude(t => t.Booking).ThenInclude(b => b.User)
            .Include(p => p.Trip).ThenInclude(t => t.Booking).ThenInclude(b => b.Vehicle).AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.PaymentStatus == status);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            if (IsIdQuery(s, out var id)) query = query.Where(p => p.PaymentId == id || p.TripId == id);
            else query = query.Where(p => p.Trip.Booking.User.Email.Contains(s) || p.Trip.Booking.Vehicle.RegistrationNumber.Contains(s)
                || (p.ExternalTransactionId != null && p.ExternalTransactionId.Contains(s)) || p.Trip.Booking.User.LastName.Contains(s)
                || (p.Trip.Booking.User.FirstName + " " + p.Trip.Booking.User.LastName).Contains(s) || (p.Trip.Booking.User.LastName + " " + p.Trip.Booking.User.FirstName).Contains(s));
        }
        return await query.OrderByDescending(p => p.PaymentDate).Take(300).ToListAsync();
    }

    public async Task<SearchResults> SearchAsync(string? q)
    {
        var r = new SearchResults { Query = q?.Trim() ?? "" };
        if (r.Query.Length < 2) return r;
        var s = r.Query;
        r.Users = await _db.Users.AsNoTracking().Include(u => u.Role)
            .Where(u => u.Email.Contains(s) || u.FirstName.Contains(s) || u.LastName.Contains(s) || u.Phone.Contains(s)
                || (u.FirstName + " " + u.LastName).Contains(s) || (u.LastName + " " + u.FirstName).Contains(s)).Take(20).ToListAsync();
        r.Vehicles = await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType).Where(v => v.RegistrationNumber.Contains(s)).Take(20).ToListAsync();
        r.Bookings = await BookingsAsync(null, s);
        r.Bookings = r.Bookings.Take(20).ToList();
        r.Trips = (await TripsAsync(null, s)).Take(20).ToList();
        r.Payments = (await PaymentsAsync(null, s)).Take(20).ToList();
        return r;
    }

    public async Task<Dictionary<string, int>> FleetCountsAsync()
    {
        var rows = await _db.Vehicles.AsNoTracking().GroupBy(v => v.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        return rows.ToDictionary(x => x.Key, x => x.N);
    }

    public async Task<int> LowBatteryCountAsync()
    {
        var low = (byte)_vehicles.LowBatteryThreshold;
        return await _db.Vehicles.CountAsync(v => v.BatteryLevel != null && v.BatteryLevel < low);
    }

    /// <summary>Транспорт, що потребує уваги оператора: не «справний» або із зарядом нижче порога (B19: перелік, а не лише лічильники).</summary>
    public async Task<List<Vehicle>> AttentionAsync()
    {
        var low = (byte)_vehicles.LowBatteryThreshold;
        return await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType)
            .Where(v => v.TechnicalCondition != "good" || (v.BatteryLevel != null && v.BatteryLevel < low))
            .OrderBy(v => v.TechnicalCondition == "faulty" ? 0 : 1).ThenBy(v => v.BatteryLevel).ThenBy(v => v.RegistrationNumber).Take(50).ToListAsync();
    }

    public Task<int> FaultyCountAsync() => _db.Vehicles.CountAsync(v => v.TechnicalCondition == "faulty");
}
