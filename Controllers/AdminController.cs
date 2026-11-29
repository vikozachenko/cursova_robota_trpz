using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Controllers;

/// <summary>Адміністративна панель (UC-11, 12, 13 + журнал аудиту). Доступна лише ролі administrator.</summary>
[Authorize(Roles = RoleNames.Administrator)]
public class AdminController : AppController
{
    private readonly MicroMobilityContext _db;
    private readonly UserService _users;
    private readonly VehicleService _vehicles;
    private readonly TariffService _tariffs;
    private readonly ZoneService _zones;
    private readonly StatisticsService _stats;

    public AdminController(MicroMobilityContext db, UserService users, VehicleService vehicles, TariffService tariffs, ZoneService zones, StatisticsService stats)
    { _db = db; _users = users; _vehicles = vehicles; _tariffs = tariffs; _zones = zones; _stats = stats; }

    // ---------- Dashboard ----------
    public async Task<IActionResult> Index()
    {
        var vm = new AdminDashboardViewModel
        {
            Stats = await _stats.GetAsync(null, null),
            Recent = await _db.AuditLogs.AsNoTracking().Include(a => a.User).OrderByDescending(a => a.CreatedAt).Take(8).ToListAsync()
        };
        return View(vm);
    }

    // ---------- Users (UC-11) ----------
    public async Task<IActionResult> Users(string? q, long? roleId, string? status) =>
        View(new UsersViewModel { Q = q, RoleId = roleId, Status = status, Roles = await _users.RolesAsync(), Users = await _users.ListAsync(q, roleId, status) });

    public async Task<IActionResult> UserDetails(long id)
    {
        var u = await _users.GetAsync(id);
        if (u == null) return NotFound();
        var vm = new UserDetailsViewModel
        {
            User = u, Roles = await _users.RolesAsync(),
            Bookings = await _db.Bookings.CountAsync(b => b.UserId == id),
            Trips = await _db.Trips.CountAsync(t => t.Booking.UserId == id),
            Maintenances = await _db.Maintenances.CountAsync(m => m.UserId == id),
            Recent = await _db.AuditLogs.AsNoTracking().Where(a => a.UserId == id).OrderByDescending(a => a.CreatedAt).Take(10).ToListAsync()
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> UserCreate() => View(new FormPage<UserCreateViewModel> { Form = new UserCreateViewModel(), Roles = await _users.RolesAsync() });

    [HttpPost]
    public async Task<IActionResult> UserCreate([Bind(Prefix = "Form")] UserCreateViewModel m)
    {
        var page = new FormPage<UserCreateViewModel> { Form = m, Roles = await _users.RolesAsync() };
        if (!ModelState.IsValid) return View(page);
        var res = await _users.CreateAsync(m, CurrentUserId);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View(page); }
        FlashOk("Обліковий запис створено.");
        return RedirectToAction(nameof(UserDetails), new { id = res.Value!.UserId });
    }

    [HttpPost]
    public async Task<IActionResult> UserStatus(long id, string status)
    {
        var res = await _users.SetStatusAsync(id, status, CurrentUserId);
        if (res.Ok) FlashOk(status == "blocked" ? "Користувача заблоковано." : "Користувача розблоковано."); else FlashErr(res.Error!);
        return Back(nameof(Users));
    }

    [HttpPost]
    public async Task<IActionResult> UserRole(long id, long roleId)
    {
        var res = await _users.ChangeRoleAsync(id, roleId, CurrentUserId);
        if (res.Ok) FlashOk("Роль оновлено."); else FlashErr(res.Error!);
        return RedirectToAction(nameof(UserDetails), new { id });
    }

    public async Task<IActionResult> Roles() => View(await _users.RolesWithCountsAsync());

    // ---------- Vehicles (UC-12) ----------
    public async Task<IActionResult> Vehicles([FromQuery] VehicleFilter f) =>
        View(new VehicleIndexViewModel { Filter = f, Types = await _vehicles.TypesAsync(), Rows = await _vehicles.SearchAsync(CheckFilter(f)) });

    [HttpGet]
    public async Task<IActionResult> VehicleCreate() =>
        View("VehicleForm", new FormPage<VehicleFormViewModel> { Form = new VehicleFormViewModel(), Types = await _vehicles.TypesAsync() });

    [HttpGet]
    public async Task<IActionResult> VehicleEdit(long id)
    {
        var form = await _vehicles.GetFormAsync(id);
        if (form == null) return NotFound();
        return View("VehicleForm", new FormPage<VehicleFormViewModel> { Form = form, IsEdit = true, Types = await _vehicles.TypesAsync() });
    }

    [HttpPost]
    public async Task<IActionResult> VehicleSave([Bind(Prefix = "Form")] VehicleFormViewModel m)
    {
        var page = new FormPage<VehicleFormViewModel> { Form = m, IsEdit = m.VehicleId != null, Types = await _vehicles.TypesAsync() };
        if (!ModelState.IsValid) return View("VehicleForm", page);
        var res = await _vehicles.SaveAsync(m, CurrentUserId);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View("VehicleForm", page); }
        FlashOk(m.VehicleId == null ? "Транспорт додано." : "Зміни збережено.");
        return RedirectToAction(nameof(Vehicles));
    }

    [HttpPost]
    public async Task<IActionResult> VehicleDelete(long id)
    {
        var res = await _vehicles.DeleteAsync(id, CurrentUserId);
        if (res.Ok) FlashOk("Транспорт видалено."); else FlashErr(res.Error!);
        return RedirectToAction(nameof(Vehicles));
    }

    // ---------- Vehicle types ----------
    public async Task<IActionResult> VehicleTypes() =>
        View(await _db.VehicleTypes.AsNoTracking().Include(t => t.Vehicles).OrderBy(t => t.TypeId).ToListAsync());

    [HttpGet]
    public IActionResult VehicleTypeCreate() => View("VehicleTypeForm", new FormPage<VehicleTypeFormViewModel> { Form = new VehicleTypeFormViewModel() });

    [HttpGet]
    public async Task<IActionResult> VehicleTypeEdit(long id)
    {
        var t = await _db.VehicleTypes.AsNoTracking().FirstOrDefaultAsync(x => x.TypeId == id);
        if (t == null) return NotFound();
        return View("VehicleTypeForm", new FormPage<VehicleTypeFormViewModel> { IsEdit = true, Form = new VehicleTypeFormViewModel { TypeId = t.TypeId, TypeName = t.TypeName, Description = t.Description } });
    }

    [HttpPost]
    public async Task<IActionResult> VehicleTypeSave([Bind(Prefix = "Form")] VehicleTypeFormViewModel m)
    {
        var page = new FormPage<VehicleTypeFormViewModel> { Form = m, IsEdit = m.TypeId != null };
        if (!ModelState.IsValid) return View("VehicleTypeForm", page);
        var res = await _vehicles.SaveTypeAsync(m, CurrentUserId);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View("VehicleTypeForm", page); }
        FlashOk("Тип транспорту збережено.");
        return RedirectToAction(nameof(VehicleTypes));
    }

    // ---------- Tariffs (UC-13) ----------
    public async Task<IActionResult> Tariffs() => View(await _tariffs.ListAsync());

    [HttpGet]
    public IActionResult TariffCreate() => View("TariffForm", new FormPage<TariffFormViewModel> { Form = new TariffFormViewModel() });

    [HttpGet]
    public async Task<IActionResult> TariffEdit(long id)
    {
        var form = await _tariffs.GetFormAsync(id);
        if (form == null) return NotFound();
        return View("TariffForm", new FormPage<TariffFormViewModel> { Form = form, IsEdit = true });
    }

    [HttpPost]
    public async Task<IActionResult> TariffSave([Bind(Prefix = "Form")] TariffFormViewModel m)
    {
        var page = new FormPage<TariffFormViewModel> { Form = m, IsEdit = m.TariffId != null };
        if (!ModelState.IsValid) return View("TariffForm", page);
        var res = await _tariffs.SaveAsync(m, CurrentUserId);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View("TariffForm", page); }
        FlashOk(res.Value!);
        return RedirectToAction(nameof(Tariffs));
    }

    [HttpPost]
    public async Task<IActionResult> TariffStatus(long id, string status)
    {
        var res = await _tariffs.SetStatusAsync(id, status, CurrentUserId);
        if (res.Ok) FlashOk(status == "active" ? "Тариф активовано." : "Тариф деактивовано."); else FlashErr(res.Error!);
        return RedirectToAction(nameof(Tariffs));
    }

    // ---------- Zones (UC-13) ----------
    public async Task<IActionResult> Zones() =>
        View(new ZonesPage { Zones = await _db.Zones.AsNoTracking().OrderBy(z => z.ZoneId).ToListAsync(), Geo = (await _zones.LoadAsync()).Zones });

    [HttpGet]
    public IActionResult ZoneCreate() => View("ZoneForm", new FormPage<ZoneFormViewModel> { Form = new ZoneFormViewModel { South = 50.44, North = 50.45, West = 30.52, East = 30.53 } });

    [HttpGet]
    public async Task<IActionResult> ZoneEdit(long id)
    {
        var form = await _zones.GetFormAsync(id);
        if (form == null) return NotFound();
        return View("ZoneForm", new FormPage<ZoneFormViewModel> { Form = form, IsEdit = true });
    }

    [HttpPost]
    public async Task<IActionResult> ZoneSave([Bind(Prefix = "Form")] ZoneFormViewModel m)
    {
        var page = new FormPage<ZoneFormViewModel> { Form = m, IsEdit = m.ZoneId != null };
        if (!ModelState.IsValid) return View("ZoneForm", page);
        var res = m.ZoneId == null ? (Result)await _zones.CreateAsync(m, CurrentUserId) : await _zones.UpdateAsync(m, CurrentUserId);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View("ZoneForm", page); }
        FlashOk("Зону збережено.");
        return RedirectToAction(nameof(Zones));
    }

    // ---------- Audit ----------
    public async Task<IActionResult> AuditLogs(string? q, string? result, string? entityType)
    {
        var query = _db.AuditLogs.AsNoTracking().Include(a => a.User).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) { var s = q.Trim(); query = query.Where(a => a.Action.Contains(s) || (a.Description != null && a.Description.Contains(s)) || (a.User != null && a.User.Email.Contains(s))); }
        if (!string.IsNullOrWhiteSpace(result)) query = query.Where(a => a.Result == result);
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(a => a.EntityType == entityType);
        return View(new AuditViewModel
        {
            Q = q, Result = result, EntityType = entityType,
            EntityTypes = await _db.AuditLogs.AsNoTracking().Select(a => a.EntityType).Distinct().OrderBy(x => x).ToListAsync(),
            Items = await query.OrderByDescending(a => a.CreatedAt).Take(300).ToListAsync()
        });
    }
}
