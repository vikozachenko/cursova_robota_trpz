namespace MicroMobility.Web.Models.Entities;

public class Role
{
    public long RoleId { get; set; }
    public string RoleName { get; set; } = "";
    public string? Description { get; set; }
    public List<User> Users { get; set; } = new();
}

public class User
{
    public long UserId { get; set; }
    public long RoleId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime RegistrationDate { get; set; }
    public string AccountStatus { get; set; } = "active";
    public Role Role { get; set; } = null!;
    public List<Booking> Bookings { get; set; } = new();
    public List<Maintenance> Maintenances { get; set; } = new();
    public List<AuditLog> AuditLogs { get; set; } = new();
    public string FullName => (FirstName + " " + LastName).Trim();
}

public class VehicleType
{
    public long TypeId { get; set; }
    public string TypeName { get; set; } = "";
    public string? Description { get; set; }
    public List<Vehicle> Vehicles { get; set; } = new();
}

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

public class Booking
{
    public long BookingId { get; set; }
    public long UserId { get; set; }
    public long VehicleId { get; set; }
    public DateTime CreationDate { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime ExpirationTime { get; set; }
    public string Status { get; set; } = "active";
    /// <summary>Заповнюється, коли бронювання скасував оператор (UC-15).</summary>
    public long? CancelledByUserId { get; set; }
    public string? CancelReason { get; set; }
    public User User { get; set; } = null!;
    public User? CancelledBy { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
    public Trip? Trip { get; set; }
}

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

/// <summary>Зона. Поле geographic_boundaries (POLYGON) свідомо НЕ мапиться в EF — читається/пишеться через ZoneService (ST_AsGeoJSON / ST_GeomFromText).</summary>
public class Zone
{
    public long ZoneId { get; set; }
    public string ZoneName { get; set; } = "";
    public string ZoneType { get; set; } = "permitted";
    public string? Description { get; set; }
    public string Status { get; set; } = "active";
}

/// <summary>Поїздка. УВАГА: у TRIP немає user_id і vehicle_id — вони визначаються через Booking.</summary>
public class Trip
{
    public long TripId { get; set; }
    public long BookingId { get; set; }
    public long TariffId { get; set; }
    public long StartZoneId { get; set; }
    public long? EndZoneId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public decimal StartLatitude { get; set; }
    public decimal StartLongitude { get; set; }
    public decimal? EndLatitude { get; set; }
    public decimal? EndLongitude { get; set; }
    public decimal? TotalCost { get; set; }
    public string Status { get; set; } = "active";
    /// <summary>Хто примусово завершив поїздку (оператор/адміністратор); null — завершив сам користувач.</summary>
    public long? EndedByUserId { get; set; }
    public string? EndReason { get; set; }
    public Booking Booking { get; set; } = null!;
    public Tariff Tariff { get; set; } = null!;
    public Zone StartZone { get; set; } = null!;
    public Zone? EndZone { get; set; }
    public User? EndedBy { get; set; }
    public List<Payment> Payments { get; set; } = new();
}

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

public class AuditLog
{
    public long AuditId { get; set; }
    public long? UserId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public long? EntityId { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Result { get; set; } = "success";
    public User? User { get; set; }
}
