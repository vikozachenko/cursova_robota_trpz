using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-07/08/10: початок, завершення та історія поїздок.</summary>
[Authorize(Roles = RoleNames.Customer)]
public class TripController : AppController
{
    private readonly TripService _trips;
    public TripController(TripService trips) { _trips = trips; }

    public async Task<IActionResult> Index() => View(await _trips.ListForUserAsync(CurrentUserId));

    public async Task<IActionResult> Details(long id)
    {
        var trip = await _trips.GetForUserAsync(CurrentUserId, id); // чужі поїздки недоступні: фільтр за власником
        if (trip == null) return NotFound();
        var vm = new TripDetailsViewModel { Trip = trip, Paid = trip.Payments.Any(p => p.PaymentStatus == "successful") };
        if (trip.Status == "active")
        {
            var (units, cost) = TariffService.Calculate(trip.Tariff, trip.StartTime, DateTime.UtcNow);
            vm.LiveUnits = units; vm.LiveCost = cost;
        }
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Start(long bookingId, long tariffId)
    {
        var res = await _trips.StartAsync(CurrentUserId, bookingId, tariffId);
        if (!res.Ok) { FlashErr(res.Error!); return RedirectToAction("Index", "Booking"); }
        FlashOk("Поїздку розпочато. Гарної дороги!");
        return RedirectToAction(nameof(Details), new { id = res.Value!.TripId });
    }

    [HttpPost]
    public async Task<IActionResult> End(TripEndViewModel m)
    {
        if (!ModelState.IsValid || m.Latitude == null || m.Longitude == null)
        {
            FlashErr("Оберіть місце завершення на карті.");
            return RedirectToAction(nameof(Details), new { id = m.TripId });
        }
        var res = await _trips.EndAsync(CurrentUserId, m.TripId, (double)m.Latitude.Value, (double)m.Longitude.Value);
        if (!res.Ok) { FlashErr(res.Error!); return RedirectToAction(nameof(Details), new { id = m.TripId }); }
        FlashOk($"Поїздку завершено. Вартість: {Models.Ui.Money(res.Value!.TotalCost)}. Тепер можна оплатити.");
        return RedirectToAction("Pay", "Payment", new { tripId = m.TripId });
    }
}
