namespace MicroMobility.Web.Models.Entities;

public class Role
{
    public long RoleId { get; set; }
    public string RoleName { get; set; } = "";
    public string? Description { get; set; }
    public List<User> Users { get; set; } = new();
}
