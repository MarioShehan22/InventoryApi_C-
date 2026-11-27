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

    /// <summary>Amount to add/remove. For Adjustment this is the NEW total quantity.</summary>
    [Range(0, 1000000)]
    public int Quantity { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }
}

public class StockMovementResponse
{
    public int TransactionId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public StockTransactionType Type { get; set; }
    public int Quantity { get; set; }
    public int NewQuantityInStock { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class StockTransactionResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public StockTransactionType Type { get; set; }
    public int Quantity { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; }

    public static readonly Expression<Func<StockTransaction, StockTransactionResponse>> Projection = t => new StockTransactionResponse
    {
        Id = t.Id,
        ProductId = t.ProductId,
        ProductSku = t.Product!.Sku,
        ProductName = t.Product!.Name,
        Type = t.Type,
        Quantity = t.Quantity,
        Note = t.Note,
        CreatedAt = t.CreatedAt
    };
}
