using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public enum StockTakeStatus
{
    Open = 1,
    Completed = 2,
    Cancelled = 3
}

public class StockTake
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string Number { get; set; } = string.Empty;

    public StockTakeStatus Status { get; set; } = StockTakeStatus.Open;

    [StringLength(500)]
    public string? Note { get; set; }

    [StringLength(50)]
    public string? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }

    public List<StockTakeLine> Lines { get; set; } = new();
}

public class StockTakeLine
{
    public int Id { get; set; }

    public int StockTakeId { get; set; }
    public StockTake? StockTake { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    /// <summary>Set for batch-tracked products (one line per batch).</summary>
    public int? BatchId { get; set; }
    public ProductBatch? Batch { get; set; }

    /// <summary>Quantity the system expected when the stock take was started.</summary>
    public int SystemQuantity { get; set; }

    /// <summary>Quantity physically counted (null until counted).</summary>
    public int? CountedQuantity { get; set; }

    /// <summary>Counted minus system quantity, filled in when the stock take is completed.</summary>
    public int? Variance { get; set; }
}
