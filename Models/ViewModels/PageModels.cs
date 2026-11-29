using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.Services;

namespace MicroMobility.Web.Models.ViewModels;

public class HomeViewModel
{
    public int Available { get; set; }
    public int Total { get; set; }
    public int Types { get; set; }
    public int Zones { get; set; }
    public List<Vehicle> Vehicles { get; set; } = new();
    /// <summary>Причина, чому транспорт не можна забронювати (null — можна).</summary>
    public Dictionary<long, string?> Notes { get; set; } = new();
    public List<Tariff> Tariffs { get; set; } = new();
}

public class VehicleIndexViewModel
{
    public List<VehicleRow> Rows { get; set; } = new();
    public VehicleFilter Filter { get; set; } = new();
    public List<VehicleType> Types { get; set; } = new();
}

public class VehicleDetailsViewModel
{
    public Vehicle Vehicle { get; set; } = null!;
    public string? BlockReason { get; set; }
    public List<string> ZoneNames { get; set; } = new();
    public bool OutsideZones { get; set; }
    public List<Maintenance> History { get; set; } = new();
}

public class CabinetViewModel
{
    public User User { get; set; } = null!;
    public Booking? ActiveBooking { get; set; }
    public Trip? ActiveTrip { get; set; }
    public List<Trip> RecentTrips { get; set; } = new();
    public List<Trip> Unpaid { get; set; } = new();
    public int TripsCount { get; set; }
    public decimal Spent { get; set; }
}

public class BookingIndexViewModel
{
    public List<Booking> Bookings { get; set; } = new();
    public List<Tariff> Tariffs { get; set; } = new();
}

public class TripDetailsViewModel
{
    public Trip Trip { get; set; } = null!;
    public int LiveUnits { get; set; }
    public decimal LiveCost { get; set; }
    public bool Paid { get; set; }
}

public class PayPageViewModel
{
    public Trip Trip { get; set; } = null!;
    public PayViewModel Form { get; set; } = new();
}

public class ProfilePageViewModel
{
    public ProfileViewModel Profile { get; set; } = new();
    public ChangePasswordViewModel Password { get; set; } = new();
}

public class AdminDashboardViewModel
{
    public StatsResult Stats { get; set; } = null!;
    public List<AuditLog> Recent { get; set; } = new();
}

public class UsersViewModel
{
    public List<User> Users { get; set; } = new();
    public List<Role> Roles { get; set; } = new();
    public string? Q { get; set; }
    public long? RoleId { get; set; }
    public string? Status { get; set; }
}

public class UserDetailsViewModel
{
    public User User { get; set; } = null!;
    public List<Role> Roles { get; set; } = new();
    public int Bookings { get; set; }
    public int Trips { get; set; }
    public int Maintenances { get; set; }
    public List<AuditLog> Recent { get; set; } = new();
}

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

public class AuditViewModel
{
    public List<AuditLog> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Result { get; set; }
    public string? EntityType { get; set; }
    public List<string> EntityTypes { get; set; } = new();
}

public class OperatorDashboardViewModel
{
    public Dictionary<string, int> Fleet { get; set; } = new();
    public int Total { get; set; }
    public int LowBattery { get; set; }
    public int Faulty { get; set; }
    public int Threshold { get; set; }
    public List<Booking> ActiveBookings { get; set; } = new();
    public List<Trip> ActiveTrips { get; set; } = new();
    public List<Payment> FailedPayments { get; set; } = new();
    public List<Vehicle> Attention { get; set; } = new();
    public decimal Revenue { get; set; }
}

public class TechnicianDashboardViewModel
{
    public List<Vehicle> Attention { get; set; } = new();
    public List<Maintenance> InProgress { get; set; } = new();
    public int Threshold { get; set; }
}

public class MaintenancePage
{
    public MaintenanceFormViewModel Form { get; set; } = new();
    public List<Vehicle> Vehicles { get; set; } = new();
    public Maintenance? Existing { get; set; }
}

public class ZonesPage
{
    public List<Zone> Zones { get; set; } = new();
    public List<ZoneGeo> Geo { get; set; } = new();
}
