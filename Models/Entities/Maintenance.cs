namespace MicroMobility.Web.Models.Entities;

public class Maintenance
{
    public long MaintenanceId { get; set; }
    public long VehicleId { get; set; }
    public long UserId { get; set; }
    public string WorkType { get; set; } = "inspection";
    public DateTime MaintenanceDate { get; set; }
    public string? ProblemDescription { get; set; }
    public string? WorkDescription { get; set; }
    public string? Result { get; set; }
    public string Status { get; set; } = "planned";
    public Vehicle Vehicle { get; set; } = null!;
    public User User { get; set; } = null!;
}
