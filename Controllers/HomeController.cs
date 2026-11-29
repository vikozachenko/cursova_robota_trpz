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
    private readonly VehicleService _vehicles;
    public HomeController(MicroMobilityContext db, TariffService tariffs, VehicleService vehicles)
    { _db = db; _tariffs = tariffs; _vehicles = vehicles; }

    public async Task<IActionResult> Index()
    {
        var available = await _db.Vehicles.AsNoTracking().Include(v => v.VehicleType)
            .Where(v => v.Status == "available").OrderBy(v => v.RegistrationNumber).ToListAsync();
        // «Доступний» у базі ще не означає, що можна почати поїздку: зона теж має значення (M01).
        var notes = new Dictionary<long, string?>();
        foreach (var v in available)
            notes[v.VehicleId] = await _vehicles.BookingNoteAsync(v);

        var vm = new HomeViewModel
        {
            Total = await _db.Vehicles.CountAsync(),
            Available = notes.Count(n => n.Value == null),
            Types = await _db.VehicleTypes.CountAsync(),
            Zones = await _db.Zones.CountAsync(z => z.Status == "active"),
            Vehicles = available.Take(24).ToList(),
            Notes = notes,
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
