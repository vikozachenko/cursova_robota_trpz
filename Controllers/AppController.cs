using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

/// <summary>Базовий контролер: поточний користувач і flash-повідомлення (TempData).</summary>
public abstract class AppController : Controller
{
    protected long CurrentUserId => User.UserId();
    protected void FlashOk(string message) => TempData["ok"] = message;
    protected void FlashErr(string message) => TempData["err"] = message;
    protected IActionResult Back(string fallbackAction, string? controller = null)
    {
        var referer = Request.Headers.Referer.ToString();
        if (!string.IsNullOrEmpty(referer) && Uri.TryCreate(referer, UriKind.Absolute, out var u) && u.Host == Request.Host.Host)
            return Redirect(u.PathAndQuery);
        return RedirectToAction(fallbackAction, controller);
    }
}
