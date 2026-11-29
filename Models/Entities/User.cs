namespace MicroMobility.Web.Models.Entities;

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
