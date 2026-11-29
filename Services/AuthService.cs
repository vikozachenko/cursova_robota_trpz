using System.Security.Claims;
using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>UC-01: реєстрація, перевірка пароля (BCrypt), формування Claims. Використовується власна таблиця USER, а не ASP.NET Identity.</summary>
public class AuthService
{
    private readonly MicroMobilityContext _db;
    private readonly AuditService _audit;
    private readonly IMemoryCache _cache;
    private const int MaxFailures = 10;
    private static readonly TimeSpan FailWindow = TimeSpan.FromMinutes(5);

    public AuthService(MicroMobilityContext db, AuditService audit, IMemoryCache cache) { _db = db; _audit = audit; _cache = cache; }

    private static string FailKey(string email) => "login-fail:" + email;
    private int Failures(string email) => _cache.TryGetValue(FailKey(email), out int n) ? n : 0;
    private void RegisterFailure(string email) => _cache.Set(FailKey(email), Failures(email) + 1, FailWindow);

    public static string HashPassword(string password) => BCrypt.Net.BCrypt.HashPassword(password, 12);

    /// <summary>Хеші з БД мають префікс $2y$ (PHP-сумісний bcrypt). Для .NET бібліотеки нормалізуємо його до $2a$.</summary>
    public static bool VerifyPassword(string password, string hash)
    {
        if (string.IsNullOrEmpty(hash)) return false;
        if (hash.StartsWith("$2y$", StringComparison.Ordinal)) hash = "$2a$" + hash[4..];
        try { return BCrypt.Net.BCrypt.Verify(password, hash); } catch { return false; }
    }

    public async Task<Result<User>> RegisterAsync(RegisterViewModel m)
    {
        var email = m.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
            return Result<User>.Fail("Користувач із такою електронною поштою вже зареєстрований.");
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.RoleName == RoleNames.Customer);
        if (role == null) return Result<User>.Fail("У довіднику ROLE відсутня роль customer.");

        var user = new User
        {
            RoleId = role.RoleId,
            FirstName = m.FirstName.Trim(),
            LastName = m.LastName.Trim(),
            Email = email,
            Phone = m.Phone.Trim(),
            PasswordHash = HashPassword(m.Password),
            RegistrationDate = Clock.Now,
            AccountStatus = "active"
        };
        _db.Users.Add(user);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result<User>.Fail("Не вдалося створити обліковий запис. Перевірте дані."); }
        await _audit.LogAsync(user.UserId, "user.registered", "USER", user.UserId, $"Зареєстровано користувача {user.Email}.");
        user.Role = role;
        return Result<User>.Success(user);
    }

    public async Task<Result<User>> LoginAsync(string email, string password)
    {
        email = (email ?? "").Trim().ToLowerInvariant();
        // Захист від перебору пароля: після 10 невдалих спроб за 5 хвилин вхід для цього e-mail тимчасово зупиняється.
        if (Failures(email) >= MaxFailures)
            return Result<User>.Fail("Забагато невдалих спроб входу. Спробуйте за кілька хвилин.");
        var user = await _db.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email == email);
        if (user == null || !VerifyPassword(password, user.PasswordHash))
        {
            RegisterFailure(email);
            await _audit.LogAsync(user?.UserId, "auth.login", "USER", user?.UserId, $"Невдала спроба входу для {email}.", "failure");
            return Result<User>.Fail("Невірна електронна пошта або пароль.");
        }
        if (user.AccountStatus != "active")
        {
            await _audit.LogAsync(user.UserId, "auth.login", "USER", user.UserId, "Спроба входу заблокованого облікового запису.", "failure");
            return Result<User>.Fail("Обліковий запис заблоковано. Зверніться до адміністратора.");
        }
        _cache.Remove(FailKey(email));
        await _audit.LogAsync(user.UserId, "auth.login", "USER", user.UserId, "Успішний вхід.");
        return Result<User>.Success(user);
    }

    public static ClaimsPrincipal BuildPrincipal(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.RoleName)
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    public static string HomeFor(string role) => role switch
    {
        RoleNames.Administrator => "/Admin",
        RoleNames.Operator => "/Operator",
        RoleNames.Technician => "/Technician",
        _ => "/Cabinet"
    };
}
