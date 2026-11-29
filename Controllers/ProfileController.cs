using MicroMobility.Web.Data;
using MicroMobility.Web.Models.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-02: профіль. Роль і статус облікового запису через цю форму змінити не можна.</summary>
[Authorize]
public class ProfileController : AppController
{
    private readonly UserService _users;
    private readonly MicroMobilityContext _db;
    public ProfileController(UserService users, MicroMobilityContext db) { _users = users; _db = db; }

    private async Task<ProfileViewModel> LoadAsync()
    {
        var u = await _db.Users.AsNoTracking().Include(x => x.Role).FirstAsync(x => x.UserId == CurrentUserId);
        return new ProfileViewModel { FirstName = u.FirstName, LastName = u.LastName, Phone = u.Phone, Email = u.Email, RoleName = u.Role.RoleName, RegistrationDate = u.RegistrationDate };
    }

    public async Task<IActionResult> Index() => View(new ProfilePageViewModel { Profile = await LoadAsync() });

    [HttpPost]
    public async Task<IActionResult> Update([Bind(Prefix = "Profile")] ProfileViewModel m)
    {
        ModelState.Remove("Password.CurrentPassword"); ModelState.Remove("Password.NewPassword"); ModelState.Remove("Password.ConfirmPassword");
        var page = new ProfilePageViewModel { Profile = m };
        var current = await LoadAsync();
        m.Email = current.Email; m.RoleName = current.RoleName; m.RegistrationDate = current.RegistrationDate;
        if (!ModelState.IsValid) return View("Index", page);
        var res = await _users.UpdateProfileAsync(CurrentUserId, m);
        if (res.Ok) FlashOk("Профіль оновлено."); else FlashErr(res.Error!);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Password([Bind(Prefix = "Password")] ChangePasswordViewModel m)
    {
        var page = new ProfilePageViewModel { Profile = await LoadAsync(), Password = m };
        foreach (var key in ModelState.Keys.Where(k => k.StartsWith("Profile")).ToList()) ModelState.Remove(key);
        if (!ModelState.IsValid) return View("Index", page);
        var res = await _users.ChangePasswordAsync(CurrentUserId, m);
        if (!res.Ok) { ModelState.AddModelError("Password.CurrentPassword", res.Error!); return View("Index", page); }
        FlashOk("Пароль змінено.");
        return RedirectToAction(nameof(Index));
    }
}
