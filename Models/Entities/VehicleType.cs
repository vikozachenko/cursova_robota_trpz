namespace MicroMobility.Web.Models.Entities;

public class VehicleType
{
    public long TypeId { get; set; }
    public string TypeName { get; set; } = "";
    public string? Description { get; set; }
    public List<Vehicle> Vehicles { get; set; } = new();
}
