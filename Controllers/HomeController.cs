using MicroMobility.Web.Data;
using MicroMobility.Web.Models.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Controllers;

public class HomeController : AppController
{
    private readonly MicroMobilityContext _db;
    private readonly TariffService _tariffs;
    public HomeController(MicroMobilityContext db, TariffService tariffs) { _db = db; _tariffs = tariffs; }

    public async Task<IActionResult> Index()
    {
        var vm = new HomeViewModel
        {
            Total = await _db.Vehicles.CountAsync(),
            Available = await _db.Vehicles.CountAsync(v => v.Status == "available"),
            Types = await _db.VehicleTypes.CountAsync(),
            Zones = await _db.Zones.CountAsync(z => z.Status == "active"),
            Vehicles = await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType)
                .Where(v => v.Status == "available").OrderBy(v => v.RegistrationNumber).Take(24).ToListAsync(),
            Tariffs = await _tariffs.ActiveNowAsync()
        };
        return View(vm);
    }

    [Route("Home/Error")]
    [IgnoreAntiforgeryToken]
    public IActionResult Error(int? code)
    {
        ViewBag.Code = code ?? 500;
        ViewBag.Message = code switch
        {
            404 => "Сторінку не знайдено.",
            403 => "Недостатньо прав для перегляду цієї сторінки.",
            _ => "Сталася непередбачена помилка. Спробуйте ще раз."
        };
        return View();
    }
}
