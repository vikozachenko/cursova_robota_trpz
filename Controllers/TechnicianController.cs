using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>Панель технічного обслуговування (UC-18, 19, 20). Створювати й змінювати записи може лише technician; перегляд журналу — також оператор і адміністратор.</summary>
public class TechnicianController : AppController
{
    private readonly MaintenanceService _maintenance;
    private readonly VehicleService _vehicles;
    public TechnicianController(MaintenanceService maintenance, VehicleService vehicles) { _maintenance = maintenance; _vehicles = vehicles; }

    [Authorize(Roles = RoleNames.Technician)]
    public async Task<IActionResult> Index()
    {
        var all = await _maintenance.ListAsync("in_progress");
        var planned = await _maintenance.ListAsync("planned");
        return View(new TechnicianDashboardViewModel
        {
            Attention = await _maintenance.NeedsAttentionAsync(),
            InProgress = all.Concat(planned).ToList(),
            Threshold = _vehicles.LowBatteryThreshold
        });
    }

    [Authorize(Roles = RoleNames.Technician)]
    public async Task<IActionResult> Vehicles([FromQuery] VehicleFilter f) =>
        View(new VehicleIndexViewModel { Filter = f, Types = await _vehicles.TypesAsync(), Rows = await _vehicles.SearchAsync(CheckFilter(f)) });

    [Authorize(Roles = RoleNames.Staff)]
    public async Task<IActionResult> Maintenance(string? status, long? vehicleId) =>
        View(new ListViewModel<Models.Entities.Maintenance> { Status = status, Items = await _maintenance.ListAsync(status, vehicleId) });

    [HttpGet, Authorize(Roles = RoleNames.Technician)]
    public async Task<IActionResult> Create(long? vehicleId)
    {
        var rows = await _vehicles.SearchAsync(new VehicleFilter());
        return View(new MaintenancePage
        {
            Vehicles = rows.Select(r => r.Vehicle).ToList(),
            Form = new MaintenanceFormViewModel { VehicleId = vehicleId, Status = "in_progress" }
        });
    }

    [HttpPost, Authorize(Roles = RoleNames.Technician)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] MaintenanceFormViewModel m)
    {
        var rows = await _vehicles.SearchAsync(new VehicleFilter());
        var page = new MaintenancePage { Form = m, Vehicles = rows.Select(r => r.Vehicle).ToList() };
        if (!ModelState.IsValid) return View(page);
        var res = await _maintenance.CreateAsync(CurrentUserId, m);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View(page); }
        FlashOk("Запис про обслуговування створено.");
        return RedirectToAction(nameof(Edit), new { id = res.Value!.MaintenanceId });
    }

    [HttpGet, Authorize(Roles = RoleNames.Staff)]
    public async Task<IActionResult> Edit(long id)
    {
        var rec = await _maintenance.GetAsync(id);
        if (rec == null) return NotFound();
        return View(new MaintenancePage
        {
            Existing = rec,
            Form = new MaintenanceFormViewModel
            {
                MaintenanceId = rec.MaintenanceId, VehicleId = rec.VehicleId, WorkType = rec.WorkType, Status = rec.Status,
                ProblemDescription = rec.ProblemDescription, WorkDescription = rec.WorkDescription, Result = rec.Result,
                NewCondition = rec.Vehicle.TechnicalCondition, NewBattery = rec.Vehicle.BatteryLevel
            }
        });
    }

    [HttpPost, Authorize(Roles = RoleNames.Technician)]
    public async Task<IActionResult> Edit([Bind(Prefix = "Form")] MaintenanceFormViewModel m)
    {
        var rec = await _maintenance.GetAsync(m.MaintenanceId ?? 0);
        if (rec == null) return NotFound();
        if (!ModelState.IsValid) return View(new MaintenancePage { Existing = rec, Form = m });
        var res = await _maintenance.UpdateAsync(CurrentUserId, m);
        if (!res.Ok)
        {
            ModelState.AddModelError("", res.Error!);
            return View(new MaintenancePage { Existing = rec, Form = m });
        }
        var after = m.Status == "completed" ? await _maintenance.GetAsync(m.MaintenanceId ?? 0) : null;
        if (m.Status != "completed") FlashOk("Запис оновлено.");
        else if (after?.Vehicle.Status == "maintenance") FlashOk("Обслуговування завершено. Транспорт лишається на обслуговуванні: за ним є інший запис «У роботі».");
        else FlashOk("Обслуговування завершено, статус транспорту оновлено.");
        return RedirectToAction(nameof(Edit), new { id = m.MaintenanceId });
    }
}
