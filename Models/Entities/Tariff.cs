namespace MicroMobility.Web.Models.Entities;

public class Tariff
{
    public long TariffId { get; set; }
    public string TariffName { get; set; } = "";
    public decimal StartPrice { get; set; }
    public decimal PricePerUnit { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidUntil { get; set; }
    public string Status { get; set; } = "active";
    public List<Trip> Trips { get; set; } = new();
}
