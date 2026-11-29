using MicroMobility.Web.Models.Entities;

namespace MicroMobility.Web.Policies;

/// <summary>Правила, які залежать від виду транспорту: електро має заряд, звичайний велосипед — ні.</summary>
public interface IVehiclePolicy
{
    /// <summary>Причина, через яку транспорт не можна бронювати (стан, заряд), або null.</summary>
    string? BlockReason(Vehicle v, int lowBattery);

    /// <summary>Статус вільного транспорту: «available» або «unavailable».</summary>
    string IdleStatus(Vehicle v, int lowBattery);

    /// <summary>Оновлює заряд після поїздки.</summary>
    void AfterTrip(Vehicle v, int minutes, double drainPerMinute);
}

/// <summary>Електросамокат, електровелосипед: перевіряємо заряд і зменшуємо його під час поїздки.</summary>
public class ElectricPolicy : IVehiclePolicy
{
    public string? BlockReason(Vehicle v, int lowBattery)
    {
        var common = VehiclePolicies.CommonBlockReason(v);
        if (common != null) return common;
        if (v.BatteryLevel < lowBattery) return $"Критично низький заряд (< {lowBattery}%).";
        return null;
    }

    public string IdleStatus(Vehicle v, int lowBattery) =>
        BlockReason(v, lowBattery) == null ? "available" : "unavailable";

    public void AfterTrip(Vehicle v, int minutes, double drainPerMinute)
    {
        if (v.BatteryLevel == null || drainPerMinute <= 0) return;
        // Кожна розпочата хвилина знімає заряд (округлення вгору): раніше 1-хвилинна поїздка при 0,5 %/хв не знімала нічого.
        var drain = (int)Math.Ceiling(minutes * drainPerMinute);
        v.BatteryLevel = (byte)Math.Max(0, v.BatteryLevel.Value - drain);
    }
}

/// <summary>Звичайний велосипед: заряду немає, важливий лише технічний стан.</summary>
public class ManualPolicy : IVehiclePolicy
{
    public string? BlockReason(Vehicle v, int lowBattery) => VehiclePolicies.CommonBlockReason(v);

    public string IdleStatus(Vehicle v, int lowBattery) =>
        BlockReason(v, lowBattery) == null ? "available" : "unavailable";

    public void AfterTrip(Vehicle v, int minutes, double drainPerMinute) { }
}

/// <summary>Вибір правил за транспортом: якщо заряд не ведеться — це звичайний велосипед.</summary>
public static class VehiclePolicies
{
    private static readonly IVehiclePolicy Electric = new ElectricPolicy();
    private static readonly IVehiclePolicy Manual = new ManualPolicy();

    public static IVehiclePolicy For(Vehicle v) => v.BatteryLevel == null ? Manual : Electric;

    /// <summary>Правила, спільні для всього транспорту: технічний стан має бути «справний», а координати відомі.</summary>
    public static string? CommonBlockReason(Vehicle v)
    {
        if (v.TechnicalCondition == "faulty") return "Транспорт несправний.";
        if (v.TechnicalCondition != "good") return "Транспорт потребує технічної перевірки.";
        if (v.Latitude == null || v.Longitude == null) return "У транспорту немає відомих координат.";
        return null;
    }
}
