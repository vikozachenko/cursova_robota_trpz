using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-09/10: демонстраційна оплата та історія платежів.</summary>
[Authorize(Roles = RoleNames.Customer)]
public class PaymentController : AppController
{
    private readonly PaymentService _payments;
    private readonly TripService _trips;
    public PaymentController(PaymentService payments, TripService trips) { _payments = payments; _trips = trips; }

    public async Task<IActionResult> Index() =>
        View(new ListViewModel<Models.Entities.Payment> { Items = await _payments.ListForUserAsync(CurrentUserId) });

    [HttpGet]
    public async Task<IActionResult> Pay(long tripId)
    {
        var trip = await _trips.GetForUserAsync(CurrentUserId, tripId);
        if (trip == null) return NotFound();
        if (trip.Status != "completed") { FlashErr("Оплатити можна лише завершену поїздку."); return RedirectToAction("Details", "Trip", new { id = tripId }); }
        return View(new PayPageViewModel { Trip = trip, Form = new PayViewModel { TripId = tripId } });
    }

    [HttpPost]
    public async Task<IActionResult> Pay(PayViewModel m)
    {
        var res = await _payments.PayAsync(CurrentUserId, m.TripId, m.Method, m.SimulateSuccess);
        if (!res.Ok) FlashErr(res.Error!);
        else if (res.Value!.PaymentStatus == "successful") FlashOk($"Оплату {Models.Ui.Money(res.Value.Amount)} проведено (демонстраційний платіж).");
        else FlashErr("Демонстраційна оплата не пройшла. Можна спробувати ще раз.");
        return res.Ok && res.Value!.PaymentStatus == "successful"
            ? RedirectToAction("Details", "Trip", new { id = m.TripId })
            : RedirectToAction(nameof(Pay), new { tripId = m.TripId });
    }
}
