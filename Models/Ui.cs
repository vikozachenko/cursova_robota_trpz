using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MicroMobility.Web.Models;

/// <summary>Допоміжні методи відображення: українські підписи статусів, бейджі, форматування часу (БД зберігає UTC, показуємо Київ) і грошей.</summary>
public static class Ui
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly TimeZoneInfo Tz = FindTz();

    private static TimeZoneInfo FindTz()
    {
        foreach (var id in new[] { "Europe/Kyiv", "Europe/Kiev", "FLE Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { /* пробуємо наступний */ }
        }
        return TimeZoneInfo.Utc;
    }

    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Tz);

    public static string Dt(DateTime? d) => d == null ? "—" : ToLocal(d.Value).ToString("dd.MM.yyyy HH:mm", Inv);
    public static string Time(DateTime? d) => d == null ? "—" : ToLocal(d.Value).ToString("HH:mm", Inv);
    public static string Money(decimal? m) => m == null ? "—" : m.Value.ToString("0.00", Inv).Replace('.', ',') + " ₴";
    public static string Battery(byte? b) => b == null ? "—" : b + "%";
    public static string Coord(decimal? v) => v == null ? "—" : v.Value.ToString("0.000000", Inv);

    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Tz);

    /// <summary>Значення для input type="datetime-local" (київський час).</summary>
    public static string ToInput(DateTime? utc) => utc == null ? "" : ToLocal(utc.Value).ToString("yyyy-MM-dd'T'HH:mm", Inv);

    /// <summary>Тривалість у ТАРИФНИХ хвилинах: кожна розпочата хвилина рахується повністю, мінімум 1 хв —
    /// так само, як при розрахунку вартості (TariffService.Calculate), тому показаний час і сума завжди узгоджені.</summary>
    public static string Duration(DateTime start, DateTime? end)
    {
        var span = (end ?? DateTime.UtcNow) - start;
        int minutes = Math.Max(1, (int)Math.Ceiling(Math.Max(0, span.TotalMinutes) - 1e-9));
        return minutes >= 60 ? $"{minutes / 60} год {minutes % 60} хв" : $"{minutes} хв";
    }

    private static readonly Dictionary<string, (string Label, string Tone)> Map = new()
    {
        ["vehicle:available"] = ("Доступний", "ok"),
        ["vehicle:reserved"] = ("Заброньований", "lime"),
        ["vehicle:in_use"] = ("У поїздці", "dark"),
        ["vehicle:maintenance"] = ("Обслуговування", "warn"),
        ["vehicle:unavailable"] = ("Недоступний", "bad"),
        ["cond:good"] = ("Справний", "ok"),
        ["cond:needs_inspection"] = ("Потрібна перевірка", "warn"),
        ["cond:faulty"] = ("Несправний", "bad"),
        ["booking:active"] = ("Активне", "ok"),
        ["booking:converted"] = ("Розпочато поїздку", "dark"),
        ["booking:cancelled"] = ("Скасоване", "muted"),
        ["booking:expired"] = ("Прострочене", "warn"),
        ["trip:active"] = ("Триває", "lime"),
        ["trip:completed"] = ("Завершена", "ok"),
        ["pay:pending"] = ("Очікує", "warn"),
        ["pay:successful"] = ("Успішно", "ok"),
        ["pay:failed"] = ("Невдало", "bad"),
        ["pay:refunded"] = ("Повернено", "muted"),
        ["method:bank_card"] = ("Банківська картка", "muted"),
        ["method:apple_pay"] = ("Apple Pay", "muted"),
        ["method:google_pay"] = ("Google Pay", "muted"),
        ["method:cash_demo"] = ("Готівка (демо)", "muted"),
        ["work:charging"] = ("Заряджання", "muted"),
        ["work:repair"] = ("Ремонт", "muted"),
        ["work:inspection"] = ("Огляд", "muted"),
        ["maint:planned"] = ("Заплановано", "muted"),
        ["maint:in_progress"] = ("У роботі", "warn"),
        ["maint:completed"] = ("Завершено", "ok"),
        ["maint:cancelled"] = ("Скасовано", "muted"),
        ["zone:permitted"] = ("Дозволена зона", "ok"),
        ["zone:parking"] = ("Паркування", "dark"),
        ["zone:restricted"] = ("Обмежена зона", "bad"),
        ["acct:active"] = ("Активний", "ok"),
        ["acct:blocked"] = ("Заблокований", "bad"),
        ["tariff:active"] = ("Активний", "ok"),
        ["tariff:inactive"] = ("Неактивний", "muted"),
        ["zstatus:active"] = ("Активна", "ok"),
        ["zstatus:inactive"] = ("Неактивна", "muted"),
        ["role:customer"] = ("Користувач", "muted"),
        ["role:administrator"] = ("Адміністратор", "dark"),
        ["role:operator"] = ("Оператор", "lime"),
        ["role:technician"] = ("Працівник ТО", "warn"),
        ["result:success"] = ("Успішно", "ok"),
        ["result:failure"] = ("Помилка", "bad"),
    };

    public static string Label(string kind, string? code) =>
        code != null && Map.TryGetValue(kind + ":" + code, out var v) ? v.Label : (code ?? "—");

    public static IHtmlContent Badge(string kind, string? code)
    {
        var tone = code != null && Map.TryGetValue(kind + ":" + code, out var v) ? v.Tone : "muted";
        return new HtmlString($"<span class=\"badge badge-{tone}\">{WebUtility.HtmlEncode(Label(kind, code))}</span>");
    }

    public static IEnumerable<SelectListItem> Items(string kind, IEnumerable<string> codes, string? selected = null) =>
        codes.Select(c => new SelectListItem(Label(kind, c), c, c == selected));

    public static string TypeLetter(string? typeName) => typeName switch
    {
        "Електросамокат" => "С",
        "Електровелосипед" => "Е",
        _ => "В"
    };

    public static bool IsElectric(string? typeName) =>
        typeName != null && typeName.Contains("електро", StringComparison.OrdinalIgnoreCase);
}
