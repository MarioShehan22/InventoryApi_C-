using InventoryApi.Models;

namespace InventoryApi.Dtos;

public class AlertResponse
{
    public int Id { get; set; }
    public AlertType Type { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int? BatchId { get; set; }
    public string? BatchNumber { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? NotifiedAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public string? AcknowledgedBy { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

public class AlertCheckResult
{
    public int Created { get; set; }
    public int Resolved { get; set; }
    public int OpenTotal { get; set; }
    public bool Notified { get; set; }
}
