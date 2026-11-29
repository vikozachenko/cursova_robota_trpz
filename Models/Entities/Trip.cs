namespace MicroMobility.Web.Models.Entities;

/// <summary>Поїздка. УВАГА: у TRIP немає user_id і vehicle_id — вони визначаються через Booking.</summary>
public class Trip
{
    public long TripId { get; set; }
    public long BookingId { get; set; }
    public long TariffId { get; set; }
    public long StartZoneId { get; set; }
    public long? EndZoneId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public decimal StartLatitude { get; set; }
    public decimal StartLongitude { get; set; }
    public decimal? EndLatitude { get; set; }
    public decimal? EndLongitude { get; set; }
    public decimal? TotalCost { get; set; }
    public string Status { get; set; } = "active";
    /// <summary>Хто примусово завершив поїздку (оператор/адміністратор); null — завершив сам користувач.</summary>
    public long? EndedByUserId { get; set; }
    public string? EndReason { get; set; }
    public Booking Booking { get; set; } = null!;
    public Tariff Tariff { get; set; } = null!;
    public Zone StartZone { get; set; } = null!;
    public Zone? EndZone { get; set; }
    public User? EndedBy { get; set; }
    public List<Payment> Payments { get; set; } = new();
}
