using System.ComponentModel.DataAnnotations;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.Services;

namespace MicroMobility.Web.ViewModels;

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

public class UserCreateViewModel
{
    [Required(ErrorMessage = "Вкажіть ім’я"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Ім’я")] public string FirstName { get; set; } = "";
    [Required(ErrorMessage = "Вкажіть прізвище"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Прізвище")] public string LastName { get; set; } = "";
    [Required(ErrorMessage = "Вкажіть електронну пошту"), EmailAddress(ErrorMessage = "Некоректна електронна пошта"), StringLength(255, ErrorMessage = "{0}: не більше {1} символів")]
    [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", ErrorMessage = "Некоректна електронна пошта (потрібен домен, наприклад name@example.com)")] [Display(Name = "Електронна пошта")] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Вкажіть телефон"), RegularExpression(@"^\+?[0-9]{10,15}$", ErrorMessage = "Телефон: 10–15 цифр, можна з «+»")]
    [Display(Name = "Телефон")] public string Phone { get; set; } = "";
    [Required(ErrorMessage = "Вкажіть пароль"), StringLength(100, MinimumLength = 8, ErrorMessage = "Пароль — щонайменше 8 символів")]
    [DataType(DataType.Password), Display(Name = "Тимчасовий пароль")] public string Password { get; set; } = "";
    [Required(ErrorMessage = "Оберіть роль"), Display(Name = "Роль")] public long? RoleId { get; set; }
}

public class VehicleFormViewModel
{
    public long? VehicleId { get; set; }
    [Required(ErrorMessage = "Оберіть тип"), Display(Name = "Тип")] public long? TypeId { get; set; }
    [Required(ErrorMessage = "Вкажіть реєстраційний номер"), StringLength(50, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Реєстраційний номер")] public string RegistrationNumber { get; set; } = "";
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Статус")] public string Status { get; set; } = "available";
    [Range(typeof(decimal), "-90", "90", ErrorMessage = "Широта: від −90 до 90"), Display(Name = "Широта")] public decimal? Latitude { get; set; }
    [Range(typeof(decimal), "-180", "180", ErrorMessage = "Довгота: від −180 до 180"), Display(Name = "Довгота")] public decimal? Longitude { get; set; }
    [Range(0, 100, ErrorMessage = "Заряд: від 0 до 100"), Display(Name = "Заряд, %")] public int? BatteryLevel { get; set; }
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Технічний стан")] public string TechnicalCondition { get; set; } = "good";
}

public class VehicleTypeFormViewModel
{
    public long? TypeId { get; set; }
    [Required(ErrorMessage = "Вкажіть назву"), StringLength(50, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Назва типу")] public string TypeName { get; set; } = "";
    [StringLength(255, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Опис")] public string? Description { get; set; }
}

public class TariffFormViewModel
{
    public long? TariffId { get; set; }
    [Required(ErrorMessage = "Вкажіть назву"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Назва")] public string TariffName { get; set; } = "";
    [Range(typeof(decimal), "0", "100000", ErrorMessage = "Ціна має бути від 0 до 100 000 ₴")] [Display(Name = "Ціна початку поїздки, ₴")] public decimal StartPrice { get; set; }
    [Range(typeof(decimal), "0", "100000", ErrorMessage = "Ціна має бути від 0 до 100 000 ₴")] [Display(Name = "Ціна за хвилину, ₴")] public decimal PricePerUnit { get; set; }
    [Display(Name = "Діє з (київський час)")] public DateTime? ValidFrom { get; set; }
    [Display(Name = "Діє до (необов’язково)")] public DateTime? ValidUntil { get; set; }
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Статус")] public string Status { get; set; } = "active";
}

public class ZoneFormViewModel
{
    public long? ZoneId { get; set; }
    [Required(ErrorMessage = "Вкажіть назву"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Назва")] public string ZoneName { get; set; } = "";
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Тип зони")] public string ZoneType { get; set; } = "permitted";
    [StringLength(255, ErrorMessage = "{0}: не більше {1} символів")] [Display(Name = "Опис")] public string? Description { get; set; }
    [Required(ErrorMessage = "Заповніть поле «{0}»"), Display(Name = "Статус")] public string Status { get; set; } = "active";
    [Display(Name = "Оновити межі")] public bool UpdateBounds { get; set; } = true;
    [Range(-90.0, 90.0, ErrorMessage = "Широта має бути від −90 до 90")] [Display(Name = "Південна межа (широта)")] public double South { get; set; }
    [Range(-90.0, 90.0, ErrorMessage = "Широта має бути від −90 до 90")] [Display(Name = "Північна межа (широта)")] public double North { get; set; }
    [Range(-180.0, 180.0, ErrorMessage = "Довгота має бути від −180 до 180")] [Display(Name = "Західна межа (довгота)")] public double West { get; set; }
    [Range(-180.0, 180.0, ErrorMessage = "Довгота має бути від −180 до 180")] [Display(Name = "Східна межа (довгота)")] public double East { get; set; }
    /// <summary>Вершини полігона, намальованого на карті: «lat,lon;lat,lon;…». Якщо задано — замінює прямокутник.</summary>
    public string? PolygonPoints { get; set; }
}

public class ZonesPage
{
    public List<Zone> Zones { get; set; } = new();
    public List<ZoneGeo> Geo { get; set; } = new();
}

public class AuditViewModel
{
    public List<AuditLog> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Result { get; set; }
    public string? EntityType { get; set; }
    public List<string> EntityTypes { get; set; } = new();
}
