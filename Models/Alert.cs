using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public enum AlertType
{
    LowStock = 1,
    ExpiringSoon = 2,
    Expired = 3
}

public class Alert
{
    public int Id { get; set; }

    public AlertType Type { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int? BatchId { get; set; }
    public ProductBatch? Batch { get; set; }

    [Required, StringLength(300)]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Set when the alert was sent by email / Telegram.</summary>
    public DateTime? NotifiedAt { get; set; }

    public DateTime? AcknowledgedAt { get; set; }

    [StringLength(50)]
    public string? AcknowledgedBy { get; set; }

    /// <summary>Set automatically when the condition is no longer true. Null = still open.</summary>
    public DateTime? ResolvedAt { get; set; }
}
