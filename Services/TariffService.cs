using MicroMobility.Web.Data;
using MicroMobility.Web.Models;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Services;

/// <summary>Централізований розрахунок вартості (UC-08) та керування тарифами (UC-13).
/// Вартість = start_price + price_per_unit × кількість тарифних одиниць (хвилин, з округленням угору, мінімум 1).</summary>
public class TariffService
{
    private readonly MicroMobilityContext _db;
    private readonly AuditService _audit;
    public TariffService(MicroMobilityContext db, AuditService audit) { _db = db; _audit = audit; }

    public static (int Units, decimal Cost) Calculate(Tariff t, DateTime startUtc, DateTime endUtc)
    {
        var minutes = (endUtc - startUtc).TotalMinutes;
        int units = Math.Max(1, (int)Math.Ceiling(minutes - 1e-9));
        var cost = Math.Round(t.StartPrice + t.PricePerUnit * units, 2, MidpointRounding.AwayFromZero);
        if (cost < 0) cost = 0;
        return (units, cost);
    }

    public static bool IsValidNow(Tariff t, DateTime nowUtc) =>
        t.Status == "active" && t.ValidFrom <= nowUtc && (t.ValidUntil == null || t.ValidUntil > nowUtc);

    public async Task<List<Tariff>> ActiveNowAsync()
    {
        var now = Clock.Now;
        return await _db.Tariffs.AsNoTracking()
            .Where(t => t.Status == "active" && t.ValidFrom <= now && (t.ValidUntil == null || t.ValidUntil > now))
            .OrderBy(t => t.PricePerUnit).ToListAsync();
    }

    public Task<List<Tariff>> ListAsync() => _db.Tariffs.AsNoTracking().OrderByDescending(t => t.Status).ThenBy(t => t.TariffId).ToListAsync();

    public async Task<TariffFormViewModel?> GetFormAsync(long id)
    {
        var t = await _db.Tariffs.AsNoTracking().FirstOrDefaultAsync(x => x.TariffId == id);
        return t == null ? null : new TariffFormViewModel
        {
            TariffId = t.TariffId, TariffName = t.TariffName, StartPrice = t.StartPrice, PricePerUnit = t.PricePerUnit,
            ValidFrom = DateTime.Parse(Ui.ToInput(t.ValidFrom)), ValidUntil = t.ValidUntil == null ? null : DateTime.Parse(Ui.ToInput(t.ValidUntil)), Status = t.Status
        };
    }

    private static readonly DateTime MinDate = new(2000, 1, 1), MaxDate = new(2100, 1, 1);
    private const decimal MaxPrice = 100000m;

    public async Task<Result<string>> SaveAsync(TariffFormViewModel m, long adminId)
    {
        if (!St.ActiveInactive.Contains(m.Status)) return Result<string>.Fail("Недопустимий статус.");
        if (m.StartPrice < 0 || m.PricePerUnit < 0) return Result<string>.Fail("Ціни не можуть бути від’ємними.");
        if (m.StartPrice > MaxPrice || m.PricePerUnit > MaxPrice) return Result<string>.Fail("Ціна не може перевищувати 100 000 ₴.");
        if (decimal.Round(m.StartPrice, 2) != m.StartPrice || decimal.Round(m.PricePerUnit, 2) != m.PricePerUnit)
            return Result<string>.Fail("Ціна може мати не більше двох знаків після коми.");
        if ((m.ValidFrom != null && (m.ValidFrom < MinDate || m.ValidFrom >= MaxDate)) || (m.ValidUntil != null && (m.ValidUntil < MinDate || m.ValidUntil >= MaxDate)))
            return Result<string>.Fail("Дати дії тарифу мають бути в межах 2000–2099 років.");
        DateTime? from = m.ValidFrom == null ? null : Ui.ToUtc(m.ValidFrom.Value);
        DateTime? until = m.ValidUntil == null ? null : Ui.ToUtc(m.ValidUntil.Value);
        var now = Clock.Now;

        if (m.TariffId == null)
        {
            var t = new Tariff
            {
                TariffName = m.TariffName.Trim(), StartPrice = m.StartPrice, PricePerUnit = m.PricePerUnit,
                ValidFrom = from ?? now, ValidUntil = until, Status = m.Status
            };
            if (t.ValidUntil != null && t.ValidUntil <= t.ValidFrom) return Result<string>.Fail("Дата завершення дії має бути пізнішою за дату початку.");
            _db.Tariffs.Add(t);
            await _db.SaveChangesAsync();
            await _audit.LogAsync(adminId, "tariff.created", "TARIFF", t.TariffId, $"Створено тариф «{t.TariffName}».");
            return Result<string>.Success("Тариф створено.");
        }

        var tariff = await _db.Tariffs.FirstOrDefaultAsync(x => x.TariffId == m.TariffId);
        if (tariff == null) return Result<string>.Fail("Тариф не знайдено.");
        bool pricesChanged = tariff.StartPrice != m.StartPrice || tariff.PricePerUnit != m.PricePerUnit;
        bool used = await _db.Trips.AnyAsync(x => x.TariffId == tariff.TariffId);

        if (pricesChanged && used)
        {
            // Історичні поїздки посилаються на цей тариф, тому ціни не змінюємо «заднім числом»: створюємо нову версію.
            var closeAt = now > tariff.ValidFrom ? now : tariff.ValidFrom.AddSeconds(1);
            // Нова версія починає діяти не раніше моменту закриття старої: періоди версій не перетинаються.
            var newFrom = from == null || from < closeAt ? closeAt : from.Value;
            if (until != null && until <= newFrom) return Result<string>.Fail("Дата завершення дії має бути пізнішою за дату початку.");
            tariff.Status = "inactive";
            if (tariff.ValidUntil == null || tariff.ValidUntil > closeAt) tariff.ValidUntil = closeAt;
            var version = new Tariff
            {
                TariffName = m.TariffName.Trim(), StartPrice = m.StartPrice, PricePerUnit = m.PricePerUnit,
                ValidFrom = newFrom, ValidUntil = until, Status = m.Status
            };
            _db.Tariffs.Add(version);
            await _db.SaveChangesAsync();
            await _audit.LogAsync(adminId, "tariff.versioned", "TARIFF", version.TariffId,
                $"Тариф #{tariff.TariffId} уже використовувався в поїздках: створено нову версію #{version.TariffId}, старий деактивовано.");
            return Result<string>.Success("Тариф вже використовувався в поїздках, тому створено нову версію, а попередню деактивовано (історія поїздок не змінюється).");
        }

        var newFromUtc = from ?? tariff.ValidFrom;
        if (until != null && until <= newFromUtc) return Result<string>.Fail("Дата завершення дії має бути пізнішою за дату початку.");
        tariff.TariffName = m.TariffName.Trim();
        tariff.StartPrice = m.StartPrice;
        tariff.PricePerUnit = m.PricePerUnit;
        tariff.ValidFrom = newFromUtc;
        tariff.ValidUntil = until;
        tariff.Status = m.Status;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, "tariff.updated", "TARIFF", tariff.TariffId, $"Оновлено тариф «{tariff.TariffName}».");
        return Result<string>.Success("Тариф оновлено.");
    }

    public async Task<Result> SetStatusAsync(long id, string status, long adminId)
    {
        if (!St.ActiveInactive.Contains(status)) return Result.Fail("Недопустимий статус тарифу.");
        var t = await _db.Tariffs.FirstOrDefaultAsync(x => x.TariffId == id);
        if (t == null) return Result.Fail("Тариф не знайдено.");
        t.Status = status;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, status == "active" ? "tariff.activated" : "tariff.deactivated", "TARIFF", id, $"Тариф «{t.TariffName}»: статус {status}.");
        return Result.Success();
    }
}
