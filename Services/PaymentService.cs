using System.Data;
using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>UC-09/10: демонстраційна оплата. Реальні платежі та дані карток не використовуються.
/// Одна поїздка може мати кілька платіжних спроб (unique на trip_id відсутній).</summary>
public class PaymentService
{
    private readonly MicroMobilityContext _db;
    private readonly AuditService _audit;
    public PaymentService(MicroMobilityContext db, AuditService audit) { _db = db; _audit = audit; }

    public async Task<Result<Payment>> PayAsync(long userId, long tripId, string method, bool simulateSuccess)
    {
        var res = await TryPayAsync(userId, tripId, method, simulateSuccess);
        if (!res.Ok) await _audit.LogFailureAsync(userId, "payment.pay", "TRIP", tripId, "Оплату відхилено: " + res.Error);
        return res;
    }

    private async Task<Result<Payment>> TryPayAsync(long userId, long tripId, string method, bool simulateSuccess)
    {
        if (!St.PayMethod.Contains(method)) return Result<Payment>.Fail("Недопустимий спосіб оплати.");
        var owned = await _db.Trips.AsNoTracking().AnyAsync(t => t.TripId == tripId && t.Booking.UserId == userId);
        if (!owned) return Result<Payment>.Fail("Поїздку не знайдено.");

        // Блокуємо рядок ПОЇЗДКИ на час оплати: чотири паралельні запити виконуються по черзі,
        // і другий та наступні бачать уже збережений успішний (або очікуваний) платіж.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var trip = (await _db.Trips.FromSqlInterpolated($"SELECT * FROM TRIP WHERE trip_id = {tripId} FOR UPDATE").ToListAsync()).FirstOrDefault();
        if (trip == null) return Result<Payment>.Fail("Поїздку не знайдено.");
        await _db.Entry(trip).ReloadAsync();
        if (trip.Status != "completed" || trip.TotalCost == null) return Result<Payment>.Fail("Оплатити можна лише завершену поїздку.");
        if (await _db.Payments.AnyAsync(p => p.TripId == tripId && p.PaymentStatus == "successful")) return Result<Payment>.Fail("Поїздку вже сплачено.");
        if (await _db.Payments.AnyAsync(p => p.TripId == tripId && p.PaymentStatus == "pending")) return Result<Payment>.Fail("Є платіж, що очікує обробки.");

        // Демонстраційний «платіжний сервіс»: результат визначається перемикачем у формі.
        var payment = new Payment
        {
            TripId = trip.TripId, PaymentDate = Clock.Now, Amount = trip.TotalCost.Value, PaymentMethod = method,
            PaymentStatus = simulateSuccess ? "successful" : "failed",
            ExternalTransactionId = "DEMO-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant()
        };
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();
        _audit.Add(userId, simulateSuccess ? "payment.successful" : "payment.failed", "PAYMENT", payment.PaymentId,
            $"Демо-оплата поїздки #{trip.TripId}: {payment.Amount:0.00} ₴, {method}, {payment.PaymentStatus}.", simulateSuccess ? "success" : "failure");
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result<Payment>.Success(payment);
    }

    public Task<List<Payment>> ListForUserAsync(long userId) =>
        _db.Payments.AsNoTracking().Include(p => p.Trip).ThenInclude(t => t.Booking).ThenInclude(b => b.Vehicle)
            .Where(p => p.Trip.Booking.UserId == userId).OrderByDescending(p => p.PaymentDate).ToListAsync();

    /// <summary>Завершені поїздки користувача без успішної оплати.</summary>
    public async Task<decimal> SpentByUserAsync(long userId) =>
        (await _db.Payments.AsNoTracking().Where(p => p.Trip.Booking.UserId == userId && p.PaymentStatus == "successful")
            .Select(p => p.Amount).ToListAsync()).Sum();

    public Task<List<Trip>> UnpaidTripsAsync(long userId) =>
        _db.Trips.AsNoTracking().Include(t => t.Booking).ThenInclude(b => b.Vehicle).Include(t => t.Payments)
            .Where(t => t.Booking.UserId == userId && t.Status == "completed" && !t.Payments.Any(p => p.PaymentStatus == "successful"))
            .OrderByDescending(t => t.StartTime).ToListAsync();
}
