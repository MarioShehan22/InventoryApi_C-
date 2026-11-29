using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public class AuditLog
{
    public long Id { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    public int? UserId { get; set; }

    [Required, StringLength(50)]
    public string Username { get; set; } = "system";

    /// <summary>Create, Update, Delete, Login, LoginFailed, AccountLocked, Logout, PasswordChanged ...</summary>
    [Required, StringLength(30)]
    public string Action { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string EntityName { get; set; } = string.Empty;

    [StringLength(50)]
    public string? EntityId { get; set; }

    /// <summary>JSON of the old values (Update / Delete).</summary>
    public string? OldValues { get; set; }

    /// <summary>JSON of the new values (Create / Update).</summary>
    public string? NewValues { get; set; }

    [StringLength(500)]
    public string? Details { get; set; }

    [StringLength(45)]
    public string? IpAddress { get; set; }
}
