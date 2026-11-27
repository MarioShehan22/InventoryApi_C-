using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

/// <summary>Body for PUT /api/products/{id}. Stock quantity is changed only through /api/stock.</summary>
public class ProductUpdateRequest
{
    [Required, StringLength(50)]
    public string Sku { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "CategoryId is required.")]
    public int CategoryId { get; set; }

    public int? SupplierId { get; set; }

    [Range(0, 999999999)]
    public decimal UnitPrice { get; set; }

    [Range(0, int.MaxValue)]
    public int ReorderLevel { get; set; } = 5;
}

/// <summary>Body for POST /api/products. Optionally sets an opening stock quantity.</summary>
public class ProductCreateRequest : ProductUpdateRequest
{
    [Range(0, int.MaxValue)]
    public int QuantityInStock { get; set; }
}

public class ProductResponse
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string? SupplierName { get; set; }
    public decimal UnitPrice { get; set; }
    public int QuantityInStock { get; set; }
    public int ReorderLevel { get; set; }
    public bool IsLowStock { get; set; }
    public DateTime CreatedAt { get; set; }

    public static readonly Expression<Func<Product, ProductResponse>> Projection = p => new ProductResponse
    {
        Id = p.Id,
        Sku = p.Sku,
        Name = p.Name,
        Description = p.Description,
        CategoryId = p.CategoryId,
        CategoryName = p.Category!.Name,
        SupplierId = p.SupplierId,
        SupplierName = p.Supplier != null ? p.Supplier.Name : null,
        UnitPrice = p.UnitPrice,
        QuantityInStock = p.QuantityInStock,
        ReorderLevel = p.ReorderLevel,
        IsLowStock = p.QuantityInStock <= p.ReorderLevel,
        CreatedAt = p.CreatedAt
    };
}
