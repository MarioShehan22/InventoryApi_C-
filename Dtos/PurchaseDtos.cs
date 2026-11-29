using System.ComponentModel.DataAnnotations;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

public class PurchaseOrderLineRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 1000000)]
    public int QuantityOrdered { get; set; }

    /// <summary>Defaults to the product cost price.</summary>
    [Range(0, 999999999)]
    public decimal? UnitCost { get; set; }
}

public class PurchaseOrderRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "SupplierId is required.")]
    public int SupplierId { get; set; }

    public DateOnly? ExpectedDate { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    [Required, MinLength(1, ErrorMessage = "At least one line is required.")]
    public List<PurchaseOrderLineRequest> Lines { get; set; } = new();
}

public class ReceiveLineRequest
{
    [Range(1, int.MaxValue)]
    public int LineId { get; set; }

    [Range(1, 1000000)]
    public int Quantity { get; set; }

    /// <summary>Required for batch-tracked products.</summary>
    [StringLength(50)]
    public string? BatchNumber { get; set; }

    public DateOnly? ExpiryDate { get; set; }
}

public class ReceiveRequest
{
    [StringLength(300)]
    public string? Note { get; set; }

    [Required, MinLength(1, ErrorMessage = "At least one line is required.")]
    public List<ReceiveLineRequest> Lines { get; set; } = new();
}

public class PurchaseOrderSummary
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public PurchaseOrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public DateOnly? ExpectedDate { get; set; }
    public int LineCount { get; set; }
    public decimal TotalCost { get; set; }
}

public class PurchaseOrderLineResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public bool TrackBatches { get; set; }
    public int QuantityOrdered { get; set; }
    public int QuantityReceived { get; set; }
    public int QuantityRemaining => QuantityOrdered - QuantityReceived;
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
}

public class PurchaseOrderResponse
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public PurchaseOrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public DateOnly? ExpectedDate { get; set; }
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public decimal TotalCost { get; set; }
    public List<PurchaseOrderLineResponse> Lines { get; set; } = new();

    public static PurchaseOrderResponse From(PurchaseOrder po)
    {
        var lines = po.Lines.OrderBy(l => l.Id).Select(l => new PurchaseOrderLineResponse
        {
            Id = l.Id,
            ProductId = l.ProductId,
            ProductSku = l.Product?.Sku ?? string.Empty,
            ProductName = l.Product?.Name ?? string.Empty,
            TrackBatches = l.Product?.TrackBatches ?? false,
            QuantityOrdered = l.QuantityOrdered,
            QuantityReceived = l.QuantityReceived,
            UnitCost = l.UnitCost,
            LineTotal = l.QuantityOrdered * l.UnitCost
        }).ToList();

        return new PurchaseOrderResponse
        {
            Id = po.Id,
            Number = po.Number,
            SupplierId = po.SupplierId,
            SupplierName = po.Supplier?.Name ?? string.Empty,
            Status = po.Status,
            OrderDate = po.OrderDate,
            ExpectedDate = po.ExpectedDate,
            Note = po.Note,
            CreatedBy = po.CreatedBy,
            TotalCost = lines.Sum(l => l.LineTotal),
            Lines = lines
        };
    }
}
