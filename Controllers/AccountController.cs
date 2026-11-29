using MicroMobility.Web.Models.ViewModels;
using MicroMobility.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MicroMobility.Web.Controllers;

/// <summary>UC-01: реєстрація, вхід, вихід.</summary>
public class AccountController : AppController
{
    private readonly AuthService _auth;
    private readonly AuditService _audit;
    public AccountController(AuthService auth, AuditService audit) { _auth = auth; _audit = audit; }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect(AuthService.HomeFor(User.RoleName()));
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var res = await _auth.LoginAsync(m.Email, m.Password);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View(m); }
        await SignInAsync(res.Value!);
        if (!string.IsNullOrEmpty(m.ReturnUrl) && Url.IsLocalUrl(m.ReturnUrl)) return Redirect(m.ReturnUrl);
        return Redirect(AuthService.HomeFor(res.Value!.Role.RoleName));
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register() =>
        User.Identity?.IsAuthenticated == true ? Redirect(AuthService.HomeFor(User.RoleName())) : View(new RegisterViewModel());

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Register(RegisterViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var res = await _auth.RegisterAsync(m);
        if (!res.Ok) { ModelState.AddModelError("", res.Error!); return View(m); }
        await SignInAsync(res.Value!);
        FlashOk("Обліковий запис створено. Ласкаво просимо до MOBI!");
        return Redirect("/Cabinet");
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await _audit.LogAsync(CurrentUserId, "auth.logout", "USER", CurrentUserId, "Вихід із системи.");
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private Task SignInAsync(Models.Entities.User user) =>
        HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, AuthService.BuildPrincipal(user),
            new AuthenticationProperties { IsPersistent = false });
}
