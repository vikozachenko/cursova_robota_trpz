using MicroMobility.Web.Models;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-17: статистика та звіти з фільтром за періодом.</summary>
[Authorize(Roles = RoleNames.AdminOrOperator)]
public class StatisticsController : AppController
{
    private readonly StatisticsService _stats;
    public StatisticsController(StatisticsService stats) { _stats = stats; }

    public async Task<IActionResult> Index(string? period, DateTime? from, DateTime? to)
    {
        DateTime today = Ui.ToLocal(DateTime.UtcNow).Date;
        period ??= "30";
        DateTime? f, t;
        string? notice = null;
        switch (period)
        {
            case "7": f = today.AddDays(-6); t = today; break;
            case "30": f = today.AddDays(-29); t = today; break;
            case "all": f = null; t = null; break;
            default: // custom
                f = from?.Date; t = to?.Date;
                // Крайні дати (наприклад 31.12.9999) обмежуємо робочим діапазоном, щоб не отримати помилку обчислення періоду.
                var min = new DateTime(2000, 1, 1); var max = new DateTime(2100, 12, 31);
                if ((f != null && (f < min || f > max)) || (t != null && (t < min || t > max)))
                {
                    f = f == null ? null : f < min ? min : f > max ? max : f;
                    t = t == null ? null : t < min ? min : t > max ? max : t;
                    notice = "Дати поза діапазоном 2000–2100 років обмежено до цього діапазону.";
                }
                if (f != null && t != null && f > t)
                {
                    (f, t) = (t, f);
                    notice = "Кінцева дата була раніше за початкову — дати поміняно місцями.";
                }
                if (f == null && t == null) { period = "30"; f = today.AddDays(-29); t = today; }
                break;
        }
        ViewBag.Notice = notice;
        ViewBag.Period = period;
        ViewBag.From = f; ViewBag.To = t;
        return View(await _stats.GetAsync(f, t));
    }
}
