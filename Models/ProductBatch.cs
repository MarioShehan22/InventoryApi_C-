using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public class ProductBatch
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    [Required, StringLength(50)]
    public string BatchNumber { get; set; } = string.Empty;

    public DateOnly? ExpiryDate { get; set; }

    /// <summary>Remaining quantity in this batch.</summary>
    public int Quantity { get; set; }

    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
}
