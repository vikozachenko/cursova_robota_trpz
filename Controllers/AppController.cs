using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

/// <summary>Базовий контролер: поточний користувач і flash-повідомлення (TempData).</summary>
public abstract class AppController : Controller
{
    protected long CurrentUserId => User.UserId();
    protected void FlashOk(string message) => TempData["ok"] = message;
    protected void FlashErr(string message) => TempData["err"] = message;
    /// <summary>M09: фільтр з помилкою не застосовуємо, а помилку показуємо над результатами (зведення в _VehicleFilters).</summary>
    protected VehicleFilter CheckFilter(VehicleFilter f)
    {
        bool Bad(string name) => ModelState.Any(e => e.Key.EndsWith(name) && e.Value!.Errors.Count > 0);
        if (Bad(nameof(VehicleFilter.Lat)) || Bad(nameof(VehicleFilter.Lon))) { f.Lat = null; f.Lon = null; }
        if (Bad(nameof(VehicleFilter.MinBattery))) f.MinBattery = null;
        return f;
    }

    protected IActionResult Back(string fallbackAction, string? controller = null)
    {
        var referer = Request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var u) && u.Host == Request.Host.Host)
            return Redirect(u.PathAndQuery);
        return RedirectToAction(fallbackAction, controller);
    }
}
