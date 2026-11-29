namespace MicroMobility.Web.Models.Entities;

/// <summary>Зона. Поле geographic_boundaries (POLYGON) свідомо НЕ мапиться в EF — читається/пишеться через ZoneService (ST_AsGeoJSON / ST_GeomFromText).</summary>
public class Zone
{
    public long ZoneId { get; set; }
    public string ZoneName { get; set; } = "";
    public string ZoneType { get; set; } = "permitted";
    public string? Description { get; set; }
    public string Status { get; set; } = "active";
}
