namespace MicroMobility.Web.Models.Entities;

public class Booking
{
    public long BookingId { get; set; }
    public long UserId { get; set; }
    public long VehicleId { get; set; }
    public DateTime CreationDate { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime ExpirationTime { get; set; }
    public string Status { get; set; } = "active";
    /// <summary>Заповнюється, коли бронювання скасував оператор (UC-15).</summary>
    public long? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }
    public User User { get; set; } = null!;
    public User? CancelledBy { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public Trip? Trip { get; set; }
}
