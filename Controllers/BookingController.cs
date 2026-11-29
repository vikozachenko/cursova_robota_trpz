using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-05/06: бронювання (лише для ролі customer; власник перевіряється на сервері).</summary>
[Authorize(Roles = RoleNames.Customer)]
public class BookingController : AppController
{
    private readonly BookingService _bookings;
    private readonly TariffService _tariffs;
    public BookingController(BookingService bookings, TariffService tariffs) { _bookings = bookings; _tariffs = tariffs; }

    public async Task<IActionResult> Index()
    {
        await _bookings.ExpireDueAsync();
        return View(new BookingIndexViewModel { Bookings = await _bookings.ListForUserAsync(CurrentUserId), Tariffs = await _tariffs.ActiveNowAsync() });
    }

    [HttpPost]
    public async Task<IActionResult> Create(long vehicleId)
    {
        var res = await _bookings.CreateAsync(CurrentUserId, vehicleId);
        if (!res.Ok) { FlashErr(res.Error!); return RedirectToAction("Details", "Vehicle", new { id = vehicleId }); }
        FlashOk("Транспорт заброньовано. Розпочніть поїздку до завершення строку бронювання.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(long id)
    {
        var res = await _bookings.CancelAsync(CurrentUserId, id);
        if (res.Ok) FlashOk("Бронювання скасовано."); else FlashErr(res.Error!);
        return RedirectToAction(nameof(Index));
    }
}
