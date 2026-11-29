using System.ComponentModel.DataAnnotations;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.Services;

namespace MicroMobility.Web.ViewModels;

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

public class TripEndViewModel
{
    public long TripId { get; set; }
    [Required(ErrorMessage = "Вкажіть місце завершення на карті")] public decimal? Latitude { get; set; }
    [Required(ErrorMessage = "Вкажіть місце завершення на карті")] public decimal? Longitude { get; set; }
}

public class PayViewModel
{
    public long TripId { get; set; }
    [Required(ErrorMessage = "Оберіть спосіб оплати"), Display(Name = "Спосіб оплати")] public string Method { get; set; } = "bank_card";
    [Display(Name = "Демо-результат")] public bool SimulateSuccess { get; set; } = true;
}
