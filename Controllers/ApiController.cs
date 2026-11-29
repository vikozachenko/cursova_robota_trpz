using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

/// <summary>JSON-інтерфейс для карти (Leaflet). Клієнт і сервер обмінюються даними у форматі JSON.</summary>
[Route("api")]
[ApiController]
public class ApiController : ControllerBase
{
    private readonly VehicleService _vehicles;
    private readonly ZoneService _zones;
    public ApiController(VehicleService vehicles, ZoneService zones) { _vehicles = vehicles; _zones = zones; }

    /// <summary>GET /api/vehicles?typeId=&amp;status=&amp;q=&amp;minBattery=&amp;scope=all (scope=all — лише для персоналу).</summary>
    [HttpGet("vehicles")]
    public async Task<IActionResult> Vehicles([FromQuery] VehicleFilter f, string? scope = null)
    {
        bool staff = User.IsInRole(RoleNames.Administrator) || User.IsInRole(RoleNames.Operator) || User.IsInRole(RoleNames.Technician);
        if (!(scope == "all" && staff))
            f.Status = string.IsNullOrWhiteSpace(f.Status) || f.Status != "available" ? "available" : f.Status;
        var rows = await _vehicles.SearchAsync(f, 500);
        // Доступність для бронювання враховує й зону (поза зонами / в обмеженій зоні розпочати поїздку не можна).
        var notes = new Dictionary<long, string?>();
        foreach (var r in rows.Where(r => r.Vehicle.Latitude != null && r.Vehicle.Longitude != null))
        {
            var why = _vehicles.BookingBlockReason(r.Vehicle);
            if (why == null)
            {
                var start = await _zones.ResolveStartAsync((double)r.Vehicle.Latitude!.Value, (double)r.Vehicle.Longitude!.Value);
                if (!start.Ok) why = start.Error;
            }
            notes[r.Vehicle.VehicleId] = why;
        }
        var data = rows.Where(r => r.Vehicle.Latitude != null && r.Vehicle.Longitude != null).Select(r => new
        {
            id = r.Vehicle.VehicleId,
            reg = r.Vehicle.RegistrationNumber,
            typeId = r.Vehicle.TypeId,
            type = r.Vehicle.VehicleType.TypeName,
            status = r.Vehicle.Status,
            statusLabel = Models.Ui.Label("vehicle", r.Vehicle.Status),
            condition = r.Vehicle.TechnicalCondition,
            conditionLabel = Models.Ui.Label("cond", r.Vehicle.TechnicalCondition),
            battery = r.Vehicle.BatteryLevel,
            lat = r.Vehicle.Latitude,
            lon = r.Vehicle.Longitude,
            updated = Models.Ui.Dt(r.Vehicle.LocationUpdatedAt),
            distanceKm = r.DistanceKm,
            bookable = notes[r.Vehicle.VehicleId] == null,
            note = notes[r.Vehicle.VehicleId]
        });
        return Ok(data);
    }

    /// <summary>GET /api/zones — межі зон для відображення на карті (координати [lat, lon]).</summary>
    [HttpGet("zones")]
    public async Task<IActionResult> Zones()
    {
        bool staff = User.IsInRole(RoleNames.Administrator) || User.IsInRole(RoleNames.Operator) || User.IsInRole(RoleNames.Technician);
        var set = await _zones.LoadAsync();
        var data = set.Zones.Where(z => staff || z.Status == "active").Select(z => new
        {
            id = z.ZoneId, name = z.Name, type = z.Type, status = z.Status, description = z.Description,
            typeLabel = Models.Ui.Label("zone", z.Type), ring = z.Ring, center = z.Center
        });
        return Ok(data);
    }
}
