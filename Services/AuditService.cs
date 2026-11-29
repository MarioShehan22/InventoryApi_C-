using InventoryApi.Data;
using InventoryApi.Models;

namespace InventoryApi.Services;

public interface IAuditService
{
    /// <summary>Writes a custom audit entry (login, logout, lockout, ...). Data changes are audited automatically.</summary>
    Task LogAsync(string action, string entityName, string? entityId = null, string? details = null,
        string? usernameOverride = null, int? userIdOverride = null);
}

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _user;

    public AuditService(AppDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    public async Task LogAsync(string action, string entityName, string? entityId = null, string? details = null,
        string? usernameOverride = null, int? userIdOverride = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            UserId = userIdOverride ?? _user.UserId,
            Username = usernameOverride ?? _user.Username,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details?.Length > 500 ? details[..500] : details,
            IpAddress = _user.IpAddress
        });
        await _db.SaveChangesAsync();
    }
}
