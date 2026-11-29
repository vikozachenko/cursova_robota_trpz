using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>Особистий кабінет клієнта: огляд (активне бронювання, активна поїздка, історія).</summary>
[Authorize(Roles = RoleNames.Customer)]
public class CabinetController : AppController
{
    private readonly UserService _users;
    private readonly BookingService _bookings;
    private readonly TripService _trips;
    private readonly PaymentService _payments;

    public CabinetController(UserService users, BookingService bookings, TripService trips, PaymentService payments)
    { _users = users; _bookings = bookings; _trips = trips; _payments = payments; }

    public async Task<IActionResult> Index()
    {
        var uid = CurrentUserId;
        var trips = await _trips.ListForUserAsync(uid);
        var vm = new CabinetViewModel
        {
            User = (await _users.GetAsync(uid))!,
            ActiveBooking = await _bookings.ActiveForUserAsync(uid),
            ActiveTrip = await _trips.ActiveForUserAsync(uid),
            RecentTrips = trips.Take(5).ToList(),
            TripsCount = trips.Count(t => t.Status == "completed"),
            Spent = await _payments.SpentByUserAsync(uid),
            Unpaid = await _payments.UnpaidTripsAsync(uid)
        };
        return View(vm);
    }
}
