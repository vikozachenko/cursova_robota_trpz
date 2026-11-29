using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;
using MicroMobility.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace MicroMobility.Web.Services;

/// <summary>Журналювання подій у AUDIT_LOG.</summary>
public class AuditService
{
    private readonly MicroMobilityContext _db;
    public AuditService(MicroMobilityContext db) => _db = db;

    /// <summary>Додає запис до контексту без збереження (для використання всередині транзакції).</summary>
    public void Add(long? userId, string action, string entityType, long? entityId, string? description, string result = "success")
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Description = description,
            CreatedAt = Clock.Now,
            Result = result
        });
    }

    /// <summary>Журналює ВІДХИЛЕНУ дію. Спершу скидаємо відстеження змін: частину полів сервіс міг уже змінити в пам'яті до відмови,
    /// і ці невдалі зміни не повинні потрапити в БД разом із записом аудиту.</summary>
    public async Task LogFailureAsync(long? userId, string action, string entityType, long? entityId, string? description)
    {
        _db.ChangeTracker.Clear();
        await LogAsync(userId, action, entityType, entityId, description, "failure");
    }

    public async Task LogAsync(long? userId, string action, string entityType, long? entityId, string? description, string result = "success")
    {
        Add(userId, action, entityType, entityId, description, result);
        await _db.SaveChangesAsync();
    }

    public Task<List<AuditLog>> RecentAsync(int count, long? userId = null) =>
        _db.AuditLogs.AsNoTracking().Include(a => a.User)
            .Where(a => userId == null || a.UserId == userId)
            .OrderByDescending(a => a.CreatedAt).Take(count).ToListAsync();

    public async Task<AuditViewModel> SearchAsync(string? q, string? result, string? entityType)
    {
        var query = _db.AuditLogs.AsNoTracking().Include(a => a.User).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim();
            query = query.Where(a => a.Action.Contains(s) || (a.Description != null && a.Description.Contains(s)) || (a.User != null && a.User.Email.Contains(s)));
        }
        if (!string.IsNullOrWhiteSpace(result)) query = query.Where(a => a.Result == result);
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(a => a.EntityType == entityType);
        return new AuditViewModel
        {
            Q = q, Result = result, EntityType = entityType,
            EntityTypes = await _db.AuditLogs.AsNoTracking().Select(a => a.EntityType).Distinct().OrderBy(x => x).ToListAsync(),
            Items = await query.OrderByDescending(a => a.CreatedAt).Take(300).ToListAsync()
        };
    }
}
