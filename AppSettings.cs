namespace MicroMobility.Web;

/// <summary>Налаштовувані параметри демонстраційної логіки (секція "App" в appsettings.json).</summary>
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

public static class RoleNames
{
    public const string Customer = "customer";
    public const string Administrator = "administrator";
    public const string Operator = "operator";
    public const string Technician = "technician";
    public const string AdminOrOperator = Administrator + "," + Operator;
    public const string Staff = Administrator + "," + Operator + "," + Technician;
    public static readonly string[] All = { Customer, Administrator, Operator, Technician };
}

/// <summary>Допустимі значення статусів (збігаються з CHECK-обмеженнями БД).</summary>
public static class St
{
    public static readonly string[] Vehicle = { "available", "reserved", "in_use", "maintenance", "unavailable" };
    public static readonly string[] Condition = { "good", "needs_inspection", "faulty" };
    public static readonly string[] Booking = { "active", "converted", "cancelled", "expired" };
    public static readonly string[] Trip = { "active", "completed" };
    public static readonly string[] Payment = { "pending", "successful", "failed", "refunded" };
    public static readonly string[] PayMethod = { "bank_card", "apple_pay", "google_pay", "cash_demo" };
    public static readonly string[] WorkType = { "charging", "repair", "inspection" };
    public static readonly string[] Maint = { "planned", "in_progress", "completed", "cancelled" };
    public static readonly string[] Zone = { "permitted", "parking", "restricted" };
    public static readonly string[] ActiveInactive = { "active", "inactive" };
    public static readonly string[] Account = { "active", "blocked" };
}
