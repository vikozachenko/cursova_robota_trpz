using MicroMobility.Web.Data;
using MicroMobility.Web.Models.Entities;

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
}
