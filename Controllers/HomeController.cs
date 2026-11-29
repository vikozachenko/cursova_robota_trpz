using MicroMobility.Web.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

public class HomeController : AppController
{
    private readonly TariffService _tariffs;
    private readonly VehicleService _vehicles;
    public HomeController(TariffService tariffs, VehicleService vehicles) { _tariffs = tariffs; _vehicles = vehicles; }

    public async Task<IActionResult> Index()
    {
        var vm = await _vehicles.GetHomeAsync();
        vm.Tariffs = await _tariffs.ActiveNowAsync();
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
