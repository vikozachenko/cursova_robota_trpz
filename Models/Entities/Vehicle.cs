namespace MicroMobility.Web.Models.Entities;

public class Vehicle
{
    public long VehicleId { get; set; }
    public long TypeId { get; set; }
    public string RegistrationNumber { get; set; } = "";
    public string Status { get; set; } = "available";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public byte? BatteryLevel { get; set; }
    public string TechnicalCondition { get; set; } = "good";
    public DateTime? LocationUpdatedAt { get; set; }
    public VehicleType VehicleType { get; set; } = null!;
    public List<Booking> Bookings { get; set; } = new();
    public List<Maintenance> Maintenances { get; set; } = new();
}
