using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public class Product
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string Sku { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public decimal UnitPrice { get; set; }
    public int QuantityInStock { get; set; }
    public int ReorderLevel { get; set; } = 5;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<StockTransaction> Transactions { get; set; } = new();
}
