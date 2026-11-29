using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public class Product
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    public string Sku { get; set; } = string.Empty;

    /// <summary>Barcode value (Code128) / QR content. Unique when set.</summary>
    [StringLength(64)]
    public string? Barcode { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    /// <summary>Selling price.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>Purchase cost (updated when goods are received on a purchase order).</summary>
    public decimal CostPrice { get; set; }

    /// <summary>Total quantity across all batches (or the plain quantity when batches are not tracked).</summary>
    public int QuantityInStock { get; set; }

    public int ReorderLevel { get; set; } = 5;

    /// <summary>When true, stock is held in batches with expiry dates and sold first-expiry-first-out.</summary>
    public bool TrackBatches { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<StockTransaction> Transactions { get; set; } = new();
    public List<ProductBatch> Batches { get; set; } = new();
}
