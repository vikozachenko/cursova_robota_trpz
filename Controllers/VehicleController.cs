using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Mvc;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-03/04: перегляд, пошук та фільтрація транспорту (публічно).</summary>
public class VehicleController : AppController
{
    private readonly VehicleService _vehicles;
    private readonly ZoneService _zones;
    private readonly MaintenanceService _maintenance;
    public VehicleController(VehicleService vehicles, ZoneService zones, MaintenanceService maintenance)
    { _vehicles = vehicles; _zones = zones; _maintenance = maintenance; }

    public async Task<IActionResult> Index([FromQuery] VehicleFilter f, bool all = false)
    {
        // За замовчуванням показуємо лише доступний транспорт; параметр status="" (Усі) показує всі статуси.
        if (!Request.Query.ContainsKey("Status") && !all) f.Status = "available";
        var vm = new VehicleIndexViewModel { Filter = f, Types = await _vehicles.TypesAsync(), Rows = await _vehicles.SearchAsync(CheckFilter(f)) };
        return View(vm);
    }

    public async Task<IActionResult> Details(long id)
    {
        var v = await _vehicles.GetAsync(id);
        if (v == null) return NotFound();
        var vm = new VehicleDetailsViewModel { Vehicle = v, BlockReason = _vehicles.BookingBlockReason(v) };
        if (v.Latitude != null && v.Longitude != null)
        {
            var zones = await _zones.ContainingAsync((double)v.Latitude.Value, (double)v.Longitude.Value);
            vm.ZoneNames = zones.Select(z => z.Name).ToList();
            vm.OutsideZones = zones.Count == 0;
            if (vm.BlockReason == null)
            {
                var start = await _zones.ResolveStartAsync((double)v.Latitude.Value, (double)v.Longitude.Value);
                if (!start.Ok) vm.BlockReason = start.Error;
            }
        }
        if (User.IsInRole(RoleNames.Technician) || User.IsInRole(RoleNames.Administrator) || User.IsInRole(RoleNames.Operator))
            vm.History = await _maintenance.ListAsync(null, id);
        return View(vm);
    }
}
