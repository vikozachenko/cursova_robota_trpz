using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using MicroMobility.Web.Models;

namespace MicroMobility.Web.Services;

/// <summary>UC-02, UC-11: профіль і керування користувачами та правами доступу.</summary>
public class UserService
{
    private readonly MicroMobilityContext _db;
    private readonly AuditService _audit;
    public UserService(MicroMobilityContext db, AuditService audit) { _db = db; _audit = audit; }

    public Task<List<Role>> RolesAsync() => _db.Roles.AsNoTracking().OrderBy(r => r.RoleId).ToListAsync();

    public async Task<List<(Role Role, int Count)>> RolesWithCountsAsync()
    {
        var roles = await RolesAsync();
        var counts = await _db.Users.AsNoTracking().GroupBy(u => u.RoleId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        return roles.Select(r => (r, counts.FirstOrDefault(c => c.Key == r.RoleId)?.N ?? 0)).ToList();
    }

    public Task<List<User>> ListAsync(string? q, long? roleId, string? status)
    {
        var query = _db.Users.AsNoTracking().Include(u => u.Role).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            if (SearchText.IsIdQuery(s, out var id)) query = query.Where(u => u.UserId == id);
            else query = query.Where(u => u.Email.Contains(s) || u.FirstName.Contains(s) || u.LastName.Contains(s) || u.Phone.Contains(s)
                || (u.FirstName + " " + u.LastName).Contains(s) || (u.LastName + " " + u.FirstName).Contains(s));
        }
        if (roleId.HasValue) query = query.Where(u => u.RoleId == roleId.Value);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(u => u.AccountStatus == status);
        return query.OrderBy(u => u.UserId).Take(500).ToListAsync();
    }

    public Task<User?> GetAsync(long id) => _db.Users.AsNoTracking().Include(u => u.Role).FirstOrDefaultAsync(u => u.UserId == id);

    public async Task<UserDetailsViewModel?> GetDetailsAsync(long id)
    {
        var user = await GetAsync(id);
        if (user == null) return null;
        return new UserDetailsViewModel
        {
            User = user,
            Roles = await RolesAsync(),
            Bookings = await _db.Bookings.CountAsync(b => b.UserId == id),
            Trips = await _db.Trips.CountAsync(t => t.Booking.UserId == id),
            Maintenances = await _db.Maintenances.CountAsync(m => m.UserId == id),
            Recent = await _audit.RecentAsync(10, id)
        };
    }

    public async Task<ProfileViewModel> GetProfileAsync(long id)
    {
        var u = await _db.Users.AsNoTracking().Include(x => x.Role).FirstAsync(x => x.UserId == id);
        return new ProfileViewModel { FirstName = u.FirstName, LastName = u.LastName, Phone = u.Phone, Email = u.Email, RoleName = u.Role.RoleName, RegistrationDate = u.RegistrationDate };
    }

    public async Task<Result> UpdateProfileAsync(long userId, ProfileViewModel m)
    {
        var u = await _db.Users.FirstOrDefaultAsync(x => x.UserId == userId);
        if (u == null) return Result.Fail("Користувача не знайдено.");
        u.FirstName = m.FirstName.Trim(); u.LastName = m.LastName.Trim(); u.Phone = m.Phone.Trim(); // роль і статус через профіль не змінюються
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "profile.updated", "USER", userId, "Оновлено профіль.");
        return Result.Success();
    }

    public async Task<Result> ChangePasswordAsync(long userId, ChangePasswordViewModel m)
    {
        var u = await _db.Users.FirstOrDefaultAsync(x => x.UserId == userId);
        if (u == null) return Result.Fail("Користувача не знайдено.");
        if (!AuthService.VerifyPassword(m.CurrentPassword, u.PasswordHash)) return Result.Fail("Поточний пароль невірний.");
        if (m.CurrentPassword == m.NewPassword) return Result.Fail("Новий пароль має відрізнятися від поточного.");
        u.PasswordHash = AuthService.HashPassword(m.NewPassword);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(userId, "profile.password_changed", "USER", userId, "Змінено пароль.");
        return Result.Success();
    }

    public async Task<Result<User>> CreateAsync(UserCreateViewModel m, long adminId)
    {
        var email = m.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email)) return Result<User>.Fail("Електронна пошта вже використовується.");
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.RoleId == m.RoleId);
        if (role == null) return Result<User>.Fail("Оберіть коректну роль.");
        var u = new User
        {
            RoleId = role.RoleId, FirstName = m.FirstName.Trim(), LastName = m.LastName.Trim(), Email = email, Phone = m.Phone.Trim(),
            PasswordHash = AuthService.HashPassword(m.Password), RegistrationDate = Clock.Now, AccountStatus = "active"
        };
        _db.Users.Add(u);
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, "user.created", "USER", u.UserId, $"Адміністратор створив обліковий запис {u.Email} (роль {role.RoleName}).");
        return Result<User>.Success(u);
    }

    private Task<int> ActiveAdminsAsync() =>
        _db.Users.CountAsync(u => u.AccountStatus == "active" && u.Role.RoleName == RoleNames.Administrator);

    private async Task<Result> DenyAsync(long adminId, string action, long userId, string message)
    {
        await _audit.LogFailureAsync(adminId, action, "USER", userId, "Дію відхилено: " + message);
        return Result.Fail(message);
    }

    public async Task<Result> SetStatusAsync(long userId, string status, long adminId)
    {
        if (!St.Account.Contains(status)) return await DenyAsync(adminId, "user.set_status", userId, "Недопустимий статус.");
        var u = await _db.Users.Include(x => x.Role).FirstOrDefaultAsync(x => x.UserId == userId);
        if (u == null) return Result.Fail("Користувача не знайдено.");
        if (status == "blocked")
        {
            if (u.UserId == adminId) return await DenyAsync(adminId, "user.block", userId, "Не можна заблокувати власний обліковий запис.");
            if (u.Role.RoleName == RoleNames.Administrator && u.AccountStatus == "active" && await ActiveAdminsAsync() <= 1)
                return await DenyAsync(adminId, "user.block", userId, "Не можна заблокувати останнього активного адміністратора.");
        }
        u.AccountStatus = status;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, status == "blocked" ? "user.blocked" : "user.unblocked", "USER", userId, $"Користувач {u.Email}: статус {status}.");
        return Result.Success();
    }

    public async Task<Result> ChangeRoleAsync(long userId, long roleId, long adminId)
    {
        var u = await _db.Users.Include(x => x.Role).FirstOrDefaultAsync(x => x.UserId == userId);
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.RoleId == roleId);
        if (u == null || role == null) return Result.Fail("Користувача або роль не знайдено.");
        if (u.RoleId == roleId) return Result.Success();
        if (u.UserId == adminId) return await DenyAsync(adminId, "user.change_role", userId, "Не можна змінити власну роль.");
        if (u.Role.RoleName == RoleNames.Administrator && u.AccountStatus == "active" && await ActiveAdminsAsync() <= 1)
            return await DenyAsync(adminId, "user.change_role", userId, "Не можна змінити роль останнього активного адміністратора.");
        var old = u.Role.RoleName;
        u.RoleId = role.RoleId;
        await _db.SaveChangesAsync();
        await _audit.LogAsync(adminId, "user.role_changed", "USER", userId, $"Роль користувача {u.Email}: {old} → {role.RoleName}.");
        return Result.Success();
    }
}
