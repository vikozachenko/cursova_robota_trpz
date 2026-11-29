namespace MicroMobility.Web.Models.Entities;

public class Payment
{
    public long PaymentId { get; set; }
    public long TripId { get; set; }
    public DateTime PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "bank_card";
    public string PaymentStatus { get; set; } = "pending";
    public string? ExternalTransactionId { get; set; }
    public Trip Trip { get; set; } = null!;
}
