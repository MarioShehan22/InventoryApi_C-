using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public enum StockTransactionType
{
    StockIn = 1,
    StockOut = 2,
    Adjustment = 3
}

public class StockTransaction
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public StockTransactionType Type { get; set; }
    public int Quantity { get; set; }

    [StringLength(300)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
