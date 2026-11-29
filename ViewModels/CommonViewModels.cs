using MicroMobility.Web.Models.Entities;

namespace MicroMobility.Web.ViewModels;

public class FormPage<T>
{
    public T Form { get; set; } = default!;
    public List<VehicleType> Types { get; set; } = new();
    public List<Role> Roles { get; set; } = new();
    public bool IsEdit { get; set; }
    public bool IsElectricUnknown { get; set; }
}

public class ListViewModel<T>
{
    public List<T> Items { get; set; } = new();
    public string? Status { get; set; }
    public string? Q { get; set; }
}
