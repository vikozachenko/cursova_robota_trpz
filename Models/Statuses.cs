namespace MicroMobility.Web.Models;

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
