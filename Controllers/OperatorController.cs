using MicroMobility.Web.Data;
using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>Панель оператора (UC-14, 15, 16). Доступна операторам і адміністраторам; права адміністратора оператору не надаються.</summary>
[Authorize(Roles = RoleNames.AdminOrOperator)]
public class OperatorController : AppController
{
    private readonly MicroMobilityContext _db;
    private readonly OperatorService _ops;
    private readonly VehicleService _vehicles;
    private readonly StatisticsService _stats;
    private readonly TripService _trips;
    private readonly BookingService _bookings;

    public OperatorController(MicroMobilityContext db, OperatorService ops, VehicleService vehicles, StatisticsService stats,
        TripService trips, BookingService bookings)
    { _db = db; _ops = ops; _vehicles = vehicles; _stats = stats; _trips = trips; _bookings = bookings; }

    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;
        var fleet = await _ops.FleetCountsAsync();
        var stats = await _stats.GetAsync(null, null);
        var vm = new OperatorDashboardViewModel
        {
            Fleet = fleet, Total = fleet.Values.Sum(), LowBattery = await _ops.LowBatteryCountAsync(), Faulty = await _ops.FaultyCountAsync(),
            Threshold = _vehicles.LowBatteryThreshold, Revenue = stats.Revenue,
            ActiveBookings = (await _ops.BookingsAsync("active", null)).Where(b => b.ExpirationTime > now).ToList(),
            ActiveTrips = await _ops.TripsAsync("active", null),
            FailedPayments = await _ops.PaymentsAsync("failed", null),
            Attention = await _ops.AttentionAsync()
        };
        return View(vm);
    }

    public IActionResult Map() => View();

    public async Task<IActionResult> Vehicles([FromQuery] VehicleFilter f) =>
        View(new VehicleIndexViewModel { Filter = f, Types = await _vehicles.TypesAsync(), Rows = await _vehicles.SearchAsync(CheckFilter(f)) });

    public async Task<IActionResult> Bookings(string? status, string? q) =>
        View(new ListViewModel<Models.Entities.Booking> { Status = status, Q = q, Items = await _ops.BookingsAsync(status, q) });

    public async Task<IActionResult> Trips(string? status, string? q) =>
        View(new ListViewModel<Models.Entities.Trip> { Status = status, Q = q, Items = await _ops.TripsAsync(status, q) });

    public async Task<IActionResult> Payments(string? status, string? q) =>
        View(new ListViewModel<Models.Entities.Payment> { Status = status, Q = q, Items = await _ops.PaymentsAsync(status, q) });

    public async Task<IActionResult> Search(string? q) => View(await _ops.SearchAsync(q));

    // ---------- Дії оператора: усі з причиною й записом в аудит ----------

    [HttpPost]
    public async Task<IActionResult> EndTrip(long id, string? reason)
    {
        var res = await _trips.ForceEndAsync(CurrentUserId, id, reason);
        if (res.Ok) FlashOk($"Поїздку #{id} завершено оператором. До сплати клієнтом: {Models.Ui.Money(res.Value!.TotalCost)}."); else FlashErr(res.Error!);
        return Back(nameof(Trips));
    }

    [HttpPost]
    public async Task<IActionResult> CancelBooking(long id, string? reason)
    {
        var res = await _bookings.CancelByStaffAsync(CurrentUserId, id, reason);
        if (res.Ok) FlashOk($"Бронювання #{id} скасовано."); else FlashErr(res.Error!);
        return Back(nameof(Bookings));
    }

    [HttpPost]
    public async Task<IActionResult> SetVehicleStatus(long id, string status, string? reason)
    {
        var res = await _vehicles.SetStatusByStaffAsync(CurrentUserId, id, status, reason);
        if (res.Ok) FlashOk(status == "available" ? "Транспорт повернуто в обіг." : "Транспорт виведено з обігу."); else FlashErr(res.Error!);
        return Back(nameof(Vehicles));
    }
}
