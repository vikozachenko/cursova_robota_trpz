using MicroMobility.Web.Data;
using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>Особистий кабінет клієнта: огляд (активне бронювання, активна поїздка, історія).</summary>
[Authorize(Roles = RoleNames.Customer)]
public class CabinetController : AppController
{
    private readonly MicroMobilityContext _db;
    private readonly TripService _trips;
    private readonly PaymentService _payments;
    public CabinetController(MicroMobilityContext db, TripService trips, PaymentService payments) { _db = db; _trips = trips; _payments = payments; }

    public async Task<IActionResult> Index()
    {
        var uid = CurrentUserId;
        var now = DateTime.UtcNow;
        var all = await _trips.ListForUserAsync(uid);
        var vm = new CabinetViewModel
        {
            User = (await _db.Users.AsNoTracking().Include(u => u.Role).FirstAsync(u => u.UserId == uid)),
            ActiveBooking = await _db.Bookings.AsNoTracking().Include(b => b.Vehicle).ThenInclude(v => v.VehicleType)
                .Where(b => b.UserId == uid && b.Status == "active" && b.ExpirationTime > now).OrderByDescending(b => b.CreationDate).FirstOrDefaultAsync(),
            ActiveTrip = await _trips.ActiveForUserAsync(uid),
            RecentTrips = all.Take(5).ToList(),
            TripsCount = all.Count(t => t.Status == "completed"),
            Spent = (await _db.Payments.AsNoTracking().Where(p => p.Trip.Booking.UserId == uid && p.PaymentStatus == "successful").Select(p => p.Amount).ToListAsync()).Sum(),
            Unpaid = await _payments.UnpaidTripsAsync(uid)
        };
        return View(vm);
    }
}
