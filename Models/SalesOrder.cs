using System.ComponentModel.DataAnnotations;

namespace InventoryApi.Models;

public enum SalesOrderStatus
{
    Draft = 1,
    Confirmed = 2,
    Cancelled = 3
}

public enum InvoiceStatus
{
    Unpaid = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Cancelled = 4
}

public class SalesOrder
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string Number { get; set; } = string.Empty;

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public SalesOrderStatus Status { get; set; } = SalesOrderStatus.Draft;

    public DateTime OrderDate { get; set; } = DateTime.UtcNow;

    [StringLength(500)]
    public string? Note { get; set; }

    /// <summary>Order-level discount amount (currency).</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Tax percentage, e.g. 8 for 8%.</summary>
    public decimal TaxRate { get; set; }

    [StringLength(50)]
    public string? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<SalesOrderLine> Lines { get; set; } = new();
    public Invoice? Invoice { get; set; }
}

public class SalesOrderLine
{
    public int Id { get; set; }

    public int SalesOrderId { get; set; }
    public SalesOrder? SalesOrder { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>Cost price snapshot taken when the order is confirmed (for profit reports).</summary>
    public decimal UnitCost { get; set; }
}

public class Invoice
{
    public int Id { get; set; }

    [Required, StringLength(30)]
    public string Number { get; set; } = string.Empty;

    public int SalesOrderId { get; set; }
    public SalesOrder? SalesOrder { get; set; }

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public DateTime IssueDate { get; set; } = DateTime.UtcNow;
    public DateOnly DueDate { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxRate { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public decimal AmountPaid { get; set; }

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Unpaid;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Payment> Payments { get; set; } = new();
}

public class Payment
{
    public int Id { get; set; }

    public int InvoiceId { get; set; }
    public Invoice? Invoice { get; set; }

    public decimal Amount { get; set; }

    [Required, StringLength(50)]
    public string Method { get; set; } = "Cash";

    [StringLength(100)]
    public string? Reference { get; set; }

    public DateTime PaidAt { get; set; } = DateTime.UtcNow;

    [StringLength(50)]
    public string? ReceivedBy { get; set; }
}
