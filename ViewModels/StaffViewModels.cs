using System.ComponentModel.DataAnnotations;
using MicroMobility.Web.Models.Entities;

namespace MicroMobility.Web.ViewModels;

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

public class MaintenanceFormViewModel
{
    public long? MaintenanceId { get; set; }
    [Required(ErrorMessage = "Оберіть транспорт"), Display(Name = "Транспорт")] public long? VehicleId { get; set; }
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Тип робіт")] public string WorkType { get; set; } = "inspection";
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Статус")] public string Status { get; set; } = "in_progress";
    [StringLength(2000, ErrorMessage = "{0}: не більше {1} символів"), Display(Name = "Опис проблеми")] public string? ProblemDescription { get; set; }
    [StringLength(2000, ErrorMessage = "{0}: не більше {1} символів"), Display(Name = "Опис виконаних робіт")] public string? WorkDescription { get; set; }
    [StringLength(255, ErrorMessage = "{0}: не більше {1} символів"), Display(Name = "Результат")] public string? Result { get; set; }
    // Оновлення транспорту після завершення робіт (UC-20)
    [Display(Name = "Технічний стан після робіт")] public string? NewCondition { get; set; }
    [Range(0, 100, ErrorMessage = "Заряд: від 0 до 100"), Display(Name = "Заряд після робіт, %")] public int? NewBattery { get; set; }
    [Display(Name = "Статус транспорту після робіт")] public string? NewVehicleStatus { get; set; }
}
