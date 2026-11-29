using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public enum StockTransactionType
{
    StockIn = 1,
    StockOut = 2,
    /// <summary>Quantity holds the NEW total (of the product, or of the batch for batch-tracked products).</summary>
    Adjustment = 3
}

public class StockTransaction
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int? BatchId { get; set; }
    public ProductBatch? Batch { get; set; }

    public StockTransactionType Type { get; set; }
    public int Quantity { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }

    /// <summary>Manual, PurchaseOrder, SalesOrder or StockTake.</summary>
    [StringLength(30)]
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }

    [StringLength(50)]
    public string? PerformedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
