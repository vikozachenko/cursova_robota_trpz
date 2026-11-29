namespace MicroMobility.Web.Models;

/// <summary>Секція "App" в appsettings.json.</summary>
public class AppSettings
{
    /// <summary>Тривалість дії бронювання, хв (демонстраційне значення).</summary>
    public int BookingMinutes { get; set; } = 20;
    /// <summary>Поріг критично низького заряду, %. Нижче — транспорт не бронюється (демонстраційне значення).</summary>
    public int LowBatteryThreshold { get; set; } = 20;
    /// <summary>Імітація витрати заряду, % за хвилину поїздки (0 — вимкнути).</summary>
    public double BatteryDrainPerMinute { get; set; } = 0.5;
    /// <summary>Період фонової перевірки прострочених бронювань, сек.</summary>
    public int ExpirySweepSeconds { get; set; } = 30;
}
