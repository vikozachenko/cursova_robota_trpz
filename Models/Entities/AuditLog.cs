namespace MicroMobility.Web.Models.Entities;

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
