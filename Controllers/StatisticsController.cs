using MicroMobility.Web.Models;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-17: статистика та звіти з фільтром за періодом.</summary>
[Authorize(Roles = RoleNames.AdminOrOperator)]
public class StatisticsController : AppController
{
    private readonly StatisticsService _stats;
    public StatisticsController(StatisticsService stats) { _stats = stats; }

    /// <summary>Дата з поля фільтра: «2026-11-20» (з календаря) або «20.11.2026».</summary>
    private static bool TryDate(string? text, out DateTime? date)
    {
        date = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!DateTime.TryParseExact(text.Trim(), new[] { "yyyy-MM-dd", "dd.MM.yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            return false;
        date = d;
        return true;
    }

    public async Task<IActionResult> Index(string? period, string? from, string? to)
    {
        DateTime today = Ui.ToLocal(DateTime.UtcNow).Date;
        period ??= "30";
        DateTime? f, t;
        string? notice = null;
        // M09: некоректну дату не ігноруємо мовчки, а пояснюємо, що з нею не так.
        var bad = new List<string>();
        if (!TryDate(from, out var fromDate)) bad.Add($"«Від» ({from})");
        if (!TryDate(to, out var toDate)) bad.Add($"«До» ({to})");
        if (bad.Count > 0 && period == "custom")
            notice = $"Некоректна дата {string.Join(" і ", bad)}. Формат: дд.мм.рррр. ";
        switch (period)
        {
            case "7": f = today.AddDays(-6); t = today; break;
            case "30": f = today.AddDays(-29); t = today; break;
            case "all": f = null; t = null; break;
            default: // custom
                f = fromDate; t = toDate;
                // Крайні дати (наприклад 31.12.9999) обмежуємо робочим діапазоном, щоб не отримати помилку обчислення періоду.
                var min = new DateTime(2000, 1, 1); var max = new DateTime(2100, 12, 31);
                if ((f != null && (f < min || f > max)) || (t != null && (t < min || t > max)))
                {
                    f = f == null ? null : f < min ? min : f > max ? max : f;
                    t = t == null ? null : t < min ? min : t > max ? max : t;
                    notice += "Дати поза діапазоном 2000–2100 років обмежено до цього діапазону.";
                }
                if (f != null && t != null && f > t)
                {
                    (f, t) = (t, f);
                    notice += "Дата «Від» була пізніше за «До» — дати поміняно місцями.";
                }
                if (f == null && t == null)
                {
                    period = "30"; f = today.AddDays(-29); t = today;
                    if (notice != null) notice += "Показано останні 30 днів.";
                }
                break;
        }
        ViewBag.Notice = notice;
        ViewBag.Period = period;
        ViewBag.From = f; ViewBag.To = t;
        return View(await _stats.GetAsync(f, t));
    }
}
