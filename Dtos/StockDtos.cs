using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

public class StockMovementRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "ProductId is required.")]
    public int ProductId { get; set; }

    /// <summary>StockIn, StockOut or Adjustment.</summary>
    [Required]
    public StockTransactionType? Type { get; set; }

    /// <summary>Amount to add/remove. For Adjustment this is the NEW total quantity (of the batch for batch products).</summary>
    [Range(0, 1000000)]
    public int Quantity { get; set; }

    /// <summary>Required for StockIn and Adjustment of batch-tracked products. StockOut picks batches automatically (first expiry first).</summary>
    [StringLength(50)]
    public string? BatchNumber { get; set; }

    /// <summary>Optional expiry date for a new batch (StockIn).</summary>
    public DateOnly? ExpiryDate { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }
}

public class BatchAllocation
{
    public string? BatchNumber { get; set; }
    public int Quantity { get; set; }
}

public class StockMovementResponse
{
    public List<int> TransactionIds { get; set; } = new();
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public StockTransactionType Type { get; set; }
    public int Quantity { get; set; }
    public List<BatchAllocation> Batches { get; set; } = new();
    public int NewQuantityInStock { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class StockTransactionResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string? BatchNumber { get; set; }
    public StockTransactionType Type { get; set; }
    public int Quantity { get; set; }
    public string? Note { get; set; }
    public string? ReferenceType { get; set; }
    public int? ReferenceId { get; set; }
    public string? PerformedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    public static readonly Expression<Func<StockTransaction, StockTransactionResponse>> Projection = t => new StockTransactionResponse
    {
        Id = t.Id,
        ProductId = t.ProductId,
        ProductSku = t.Product!.Sku,
        ProductName = t.Product!.Name,
        BatchNumber = t.Batch != null ? t.Batch.BatchNumber : null,
        Type = t.Type,
        Quantity = t.Quantity,
        Note = t.Note,
        ReferenceType = t.ReferenceType,
        ReferenceId = t.ReferenceId,
        PerformedBy = t.PerformedBy,
        CreatedAt = t.CreatedAt
    };
}
