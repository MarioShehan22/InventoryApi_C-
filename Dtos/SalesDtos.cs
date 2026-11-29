using System.ComponentModel.DataAnnotations;
using InventoryApi.Models;
using InventoryApi.Services;

namespace InventoryApi.Dtos;

public class SalesOrderLineRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 1000000)]
    public int Quantity { get; set; }

    /// <summary>Defaults to the product selling price.</summary>
    [Range(0, 999999999)]
    public decimal? UnitPrice { get; set; }
}

public class SalesOrderRequest
{
    public int? CustomerId { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }

    /// <summary>Discount amount for the whole order.</summary>
    [Range(0, 999999999)]
    public decimal DiscountAmount { get; set; }

    /// <summary>Tax percentage, e.g. 8 for 8%.</summary>
    [Range(0, 100)]
    public decimal TaxRate { get; set; }

    [Required, MinLength(1, ErrorMessage = "At least one line is required.")]
    public List<SalesOrderLineRequest> Lines { get; set; } = new();
}

public class SalesOrderSummary
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public SalesOrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public int LineCount { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount => Money.Tax(SubTotal, DiscountAmount, TaxRate);
    public decimal Total => Money.Total(SubTotal, DiscountAmount, TaxRate);
}

public class SalesOrderLineResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public class SalesOrderResponse
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public SalesOrderStatus Status { get; set; }
    public DateTime OrderDate { get; set; }
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public int? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public List<SalesOrderLineResponse> Lines { get; set; } = new();

    public static SalesOrderResponse From(SalesOrder o)
    {
        var lines = o.Lines.OrderBy(l => l.Id).Select(l => new SalesOrderLineResponse
        {
            Id = l.Id,
            ProductId = l.ProductId,
            ProductSku = l.Product?.Sku ?? string.Empty,
            ProductName = l.Product?.Name ?? string.Empty,
            Quantity = l.Quantity,
            UnitPrice = l.UnitPrice,
            LineTotal = l.Quantity * l.UnitPrice
        }).ToList();

        var sub = lines.Sum(l => l.LineTotal);

        return new SalesOrderResponse
        {
            Id = o.Id,
            Number = o.Number,
            CustomerId = o.CustomerId,
            CustomerName = o.Customer?.Name,
            Status = o.Status,
            OrderDate = o.OrderDate,
            Note = o.Note,
            CreatedBy = o.CreatedBy,
            SubTotal = sub,
            DiscountAmount = o.DiscountAmount,
            TaxRate = o.TaxRate,
            TaxAmount = Money.Tax(sub, o.DiscountAmount, o.TaxRate),
            Total = Money.Total(sub, o.DiscountAmount, o.TaxRate),
            InvoiceId = o.Invoice?.Id,
            InvoiceNumber = o.Invoice?.Number,
            Lines = lines
        };
    }
}

// ---------------- invoices ----------------

public class PaymentRequest
{
    [Range(0.01, 999999999)]
    public decimal Amount { get; set; }

    [Required, StringLength(50)]
    public string Method { get; set; } = "Cash";

    [StringLength(100)]
    public string? Reference { get; set; }
}

public class PaymentResponse
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public DateTime PaidAt { get; set; }
    public string? ReceivedBy { get; set; }
}

public class InvoiceCustomer
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? TaxId { get; set; }
}

public class InvoiceLineResponse
{
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public class InvoiceSummary
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int SalesOrderId { get; set; }
    public string? CustomerName { get; set; }
    public DateTime IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Balance => Total - AmountPaid;
    public bool IsOverdue =>
        (Status == InvoiceStatus.Unpaid || Status == InvoiceStatus.PartiallyPaid)
        && DueDate < DateOnly.FromDateTime(DateTime.UtcNow);
}

public class InvoiceResponse
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public int SalesOrderId { get; set; }
    public string SalesOrderNumber { get; set; } = string.Empty;
    public InvoiceCustomer? Customer { get; set; }
    public DateTime IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public InvoiceStatus Status { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Balance => Total - AmountPaid;
    public bool IsOverdue =>
        (Status == InvoiceStatus.Unpaid || Status == InvoiceStatus.PartiallyPaid)
        && DueDate < DateOnly.FromDateTime(DateTime.UtcNow);
    public List<InvoiceLineResponse> Lines { get; set; } = new();
    public List<PaymentResponse> Payments { get; set; } = new();
}
