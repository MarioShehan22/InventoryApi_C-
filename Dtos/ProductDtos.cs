using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

/// <summary>Body for PUT /api/products/{id}. Stock quantity is changed only through stock movements.</summary>
public class ProductUpdateRequest
{
    [Required, StringLength(50)]
    public string Sku { get; set; } = string.Empty;

    /// <summary>Optional. Used for Code128 barcode labels and scanner lookups.</summary>
    [StringLength(64)]
    [RegularExpression(@"^[A-Za-z0-9\-\._ /]+$", ErrorMessage = "Barcode may contain letters, digits and - . _ / space only.")]
    public string? Barcode { get; set; }

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "CategoryId is required.")]
    public int CategoryId { get; set; }

    public int? SupplierId { get; set; }

    /// <summary>Selling price.</summary>
    [Range(0, 999999999)]
    public decimal UnitPrice { get; set; }

    /// <summary>Purchase cost.</summary>
    [Range(0, 999999999)]
    public decimal CostPrice { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; } = 5;

    /// <summary>Track stock per batch with expiry dates (first-expiry-first-out).</summary>
    public bool TrackBatches { get; set; }
}

/// <summary>Body for POST /api/products. Optionally sets an opening stock quantity.</summary>
public class ProductCreateRequest : ProductUpdateRequest
{
    [Range(0, int.MaxValue)]
    public int QuantityInStock { get; set; }

    /// <summary>Required for the opening stock of batch-tracked products.</summary>
    [StringLength(50)]
    public string? BatchNumber { get; set; }

    public DateOnly? ExpiryDate { get; set; }
}

public class ProductResponse
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public int QuantityInStock { get; set; }
    public int ReorderLevel { get; set; }
    public bool TrackBatches { get; set; }
    public bool IsLowStock { get; set; }
    public DateTime CreatedAt { get; set; }

    public static readonly Expression<Func<Product, ProductResponse>> Projection = p => new ProductResponse
    {
        Id = p.Id,
        Sku = p.Sku,
        Barcode = p.Barcode,
        Name = p.Name,
        Description = p.Description,
        CategoryId = p.CategoryId,
        CategoryName = p.Category!.Name,
        SupplierId = p.SupplierId,
        SupplierName = p.Supplier != null ? p.Supplier.Name : null,
        UnitPrice = p.UnitPrice,
        CostPrice = p.CostPrice,
        QuantityInStock = p.QuantityInStock,
        ReorderLevel = p.ReorderLevel,
        TrackBatches = p.TrackBatches,
        IsLowStock = p.QuantityInStock <= p.ReorderLevel,
        CreatedAt = p.CreatedAt
    };
}

public class BatchResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateOnly? ExpiryDate { get; set; }
    public int Quantity { get; set; }
    public DateTime ReceivedAt { get; set; }
    public bool IsExpired { get; set; }
    public int? DaysToExpiry { get; set; }

    public static BatchResponse From(ProductBatch b, DateOnly today) => new()
    {
        Id = b.Id,
        ProductId = b.ProductId,
        BatchNumber = b.BatchNumber,
        ExpiryDate = b.ExpiryDate,
        Quantity = b.Quantity,
        ReceivedAt = b.ReceivedAt,
        IsExpired = b.ExpiryDate.HasValue && b.ExpiryDate.Value < today,
        DaysToExpiry = b.ExpiryDate.HasValue ? b.ExpiryDate.Value.DayNumber - today.DayNumber : null
    };
}
