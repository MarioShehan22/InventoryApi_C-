using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

/// <summary>
/// Every report accepts ?format=json (default) | xlsx | pdf | csv.
/// Reports with a date range use ?from=yyyy-MM-dd&amp;to=yyyy-MM-dd (default: last 30 days).
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ReportsController : ApiBase
{
    private readonly AppDbContext _db;

    public ReportsController(AppDbContext db) => _db = db;

    /// <summary>Stock on hand valued at cost and at selling price.</summary>
    [HttpGet("stock-valuation")]
    public async Task<IActionResult> StockValuation([FromQuery] string? format)
    {
        var products = await _db.Products.AsNoTracking().Include(p => p.Category).OrderBy(p => p.Name).ToListAsync();

        var table = NewTable("Stock valuation", "stock-valuation",
            "SKU", "Product", "Category", "Qty", "Cost price", "Stock value (cost)", "Selling price", "Stock value (retail)");

        foreach (var p in products)
            table.Rows.Add(new object?[]
            {
                p.Sku, p.Name, p.Category?.Name, p.QuantityInStock, p.CostPrice, p.CostPrice * p.QuantityInStock,
                p.UnitPrice, p.UnitPrice * p.QuantityInStock
            });

        table.Rows.Add(new object?[]
        {
            string.Empty, "TOTAL", string.Empty, products.Sum(p => p.QuantityInStock), null,
            products.Sum(p => p.CostPrice * p.QuantityInStock), null, products.Sum(p => p.UnitPrice * p.QuantityInStock)
        });

        return Output(table, format);
    }

    /// <summary>Products at or below their reorder level.</summary>
    [HttpGet("low-stock")]
    public async Task<IActionResult> LowStock([FromQuery] string? format)
    {
        var products = await _db.Products.AsNoTracking()
            .Include(p => p.Category).Include(p => p.Supplier)
            .Where(p => p.QuantityInStock <= p.ReorderLevel)
            .OrderBy(p => p.QuantityInStock).ThenBy(p => p.Name)
            .ToListAsync();

        var table = NewTable("Low stock products", "low-stock",
            "SKU", "Product", "Category", "Supplier", "Qty in stock", "Reorder level", "Shortfall");

        foreach (var p in products)
            table.Rows.Add(new object?[]
            {
                p.Sku, p.Name, p.Category?.Name, p.Supplier?.Name, p.QuantityInStock, p.ReorderLevel,
                Math.Max(p.ReorderLevel - p.QuantityInStock, 0)
            });

        return Output(table, format);
    }

    /// <summary>Low-stock products with a suggested order quantity (2 x reorder level - stock) and estimated cost.</summary>
    [HttpGet("reorder-suggestions")]
    public async Task<IActionResult> ReorderSuggestions([FromQuery] string? format)
    {
        var onOpenOrders = await _db.PurchaseOrderLines
            .Where(l => l.PurchaseOrder!.Status == PurchaseOrderStatus.Draft
                        || l.PurchaseOrder.Status == PurchaseOrderStatus.Ordered
                        || l.PurchaseOrder.Status == PurchaseOrderStatus.PartiallyReceived)
            .Select(l => l.ProductId)
            .Distinct()
            .ToListAsync();

        var products = await _db.Products.AsNoTracking()
            .Include(p => p.Supplier)
            .Where(p => p.QuantityInStock <= p.ReorderLevel)
            .OrderBy(p => p.Supplier!.Name).ThenBy(p => p.Name)
            .ToListAsync();

        var table = NewTable("Reorder suggestions", "reorder-suggestions",
            "SKU", "Product", "Supplier", "Qty in stock", "Reorder level", "Suggested order qty", "Unit cost", "Estimated cost", "Already on open PO");

        foreach (var p in products)
        {
            var suggested = Math.Max(p.ReorderLevel * 2 - p.QuantityInStock, 1);
            table.Rows.Add(new object?[]
            {
                p.Sku, p.Name, p.Supplier?.Name, p.QuantityInStock, p.ReorderLevel, suggested, p.CostPrice,
                suggested * p.CostPrice, onOpenOrders.Contains(p.Id)
            });
        }

        return Output(table, format);
    }

    /// <summary>Batches that expire within N days (default 30) and, optionally, batches that already expired.</summary>
    [HttpGet("expiring")]
    public async Task<IActionResult> Expiring([FromQuery] int days = 30, [FromQuery] bool includeExpired = true,
        [FromQuery] string? format = null)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var limit = today.AddDays(Math.Clamp(days, 0, 3650));

        var query = _db.ProductBatches.AsNoTracking()
            .Include(b => b.Product)
            .Where(b => b.Quantity > 0 && b.ExpiryDate != null && b.ExpiryDate <= limit);

        if (!includeExpired) query = query.Where(b => b.ExpiryDate >= today);

        var batches = await query.OrderBy(b => b.ExpiryDate).ToListAsync();

        var table = NewTable($"Batches expiring within {days} days", "expiring-batches",
            "SKU", "Product", "Batch", "Expiry date", "Days left", "Qty", "Status");

        foreach (var b in batches)
        {
            var expiry = b.ExpiryDate!.Value;
            var daysLeft = expiry.DayNumber - today.DayNumber;
            table.Rows.Add(new object?[]
            {
                b.Product?.Sku, b.Product?.Name, b.BatchNumber, expiry, daysLeft, b.Quantity,
                daysLeft < 0 ? "Expired" : "Expiring soon"
            });
        }

        return Output(table, format);
    }

    /// <summary>All stock movements in a date range (max 5000 rows).</summary>
    [HttpGet("stock-movements")]
    public async Task<IActionResult> StockMovements([FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int? productId, [FromQuery] StockTransactionType? type, [FromQuery] string? format)
    {
        var (start, end) = DateRange(from, to);

        var query = _db.StockTransactions.AsNoTracking().Where(t => t.CreatedAt >= start && t.CreatedAt < end);
        if (productId.HasValue) query = query.Where(t => t.ProductId == productId.Value);
        if (type.HasValue) query = query.Where(t => t.Type == type.Value);

        var items = await query
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Take(5000)
            .Select(StockTransactionResponse.Projection)
            .ToListAsync();

        var table = NewTable($"Stock movements {RangeText(start, end)}", "stock-movements",
            "Date (UTC)", "SKU", "Product", "Batch", "Type", "Qty", "Reference", "Note", "By");

        foreach (var t in items)
            table.Rows.Add(new object?[]
            {
                t.CreatedAt, t.ProductSku, t.ProductName, t.BatchNumber, t.Type.ToString(), t.Quantity,
                t.ReferenceType == null ? null : $"{t.ReferenceType} {t.ReferenceId}".Trim(), t.Note, t.PerformedBy
            });

        return Output(table, format);
    }

    /// <summary>Invoices issued in a date range with totals (cancelled invoices are listed but not counted).</summary>
    [HttpGet("sales")]
    public async Task<IActionResult> Sales([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? format)
    {
        var (start, end) = DateRange(from, to);

        var invoices = await _db.Invoices.AsNoTracking()
            .Include(i => i.Customer)
            .Where(i => i.IssueDate >= start && i.IssueDate < end)
            .OrderBy(i => i.IssueDate)
            .ToListAsync();

        var table = NewTable($"Sales {RangeText(start, end)}", "sales",
            "Invoice", "Date (UTC)", "Customer", "Status", "Subtotal", "Discount", "Tax", "Total", "Paid", "Balance");

        foreach (var i in invoices)
            table.Rows.Add(new object?[]
            {
                i.Number, i.IssueDate, i.Customer?.Name ?? "Walk-in", i.Status.ToString(), i.SubTotal, i.DiscountAmount,
                i.TaxAmount, i.Total, i.AmountPaid, i.Total - i.AmountPaid
            });

        var counted = invoices.Where(i => i.Status != InvoiceStatus.Cancelled).ToList();
        table.Rows.Add(new object?[]
        {
            "TOTAL (excl. cancelled)", null, null, null, counted.Sum(i => i.SubTotal), counted.Sum(i => i.DiscountAmount),
            counted.Sum(i => i.TaxAmount), counted.Sum(i => i.Total), counted.Sum(i => i.AmountPaid),
            counted.Sum(i => i.Total - i.AmountPaid)
        });

        return Output(table, format);
    }

    /// <summary>Best-selling products by quantity (confirmed orders in the range).</summary>
    [HttpGet("top-selling")]
    public async Task<IActionResult> TopSelling([FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int top = 10, [FromQuery] string? format = null)
    {
        var (start, end) = DateRange(from, to);
        top = Math.Clamp(top, 1, 100);

        var items = await _db.SalesOrderLines.AsNoTracking()
            .Where(l => l.SalesOrder!.Status == SalesOrderStatus.Confirmed
                        && l.SalesOrder.OrderDate >= start && l.SalesOrder.OrderDate < end)
            .GroupBy(l => new { l.ProductId, l.Product!.Sku, l.Product.Name })
            .Select(g => new
            {
                g.Key.Sku,
                g.Key.Name,
                Quantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.Quantity * x.UnitPrice)
            })
            .OrderByDescending(x => x.Quantity)
            .Take(top)
            .ToListAsync();

        var table = NewTable($"Top {top} selling products {RangeText(start, end)}", "top-selling",
            "Rank", "SKU", "Product", "Qty sold", "Revenue");

        var rank = 1;
        foreach (var i in items)
            table.Rows.Add(new object?[] { rank++, i.Sku, i.Name, i.Quantity, i.Revenue });

        return Output(table, format);
    }

    /// <summary>Revenue, cost and profit per product (Admin only). Order-level discounts and tax are not included.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("profit")]
    public async Task<IActionResult> Profit([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? format)
    {
        var (start, end) = DateRange(from, to);

        var items = await _db.SalesOrderLines.AsNoTracking()
            .Where(l => l.SalesOrder!.Status == SalesOrderStatus.Confirmed
                        && l.SalesOrder.OrderDate >= start && l.SalesOrder.OrderDate < end)
            .GroupBy(l => new { l.ProductId, l.Product!.Sku, l.Product.Name })
            .Select(g => new
            {
                g.Key.Sku,
                g.Key.Name,
                Quantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.Quantity * x.UnitPrice),
                Cost = g.Sum(x => x.Quantity * x.UnitCost)
            })
            .ToListAsync();

        var table = NewTable($"Profit by product {RangeText(start, end)}", "profit",
            "SKU", "Product", "Qty sold", "Revenue", "Cost", "Profit", "Margin %");

        foreach (var i in items.OrderByDescending(x => x.Revenue - x.Cost))
        {
            var profit = i.Revenue - i.Cost;
            table.Rows.Add(new object?[]
            {
                i.Sku, i.Name, i.Quantity, i.Revenue, i.Cost, profit,
                i.Revenue == 0 ? 0m : Math.Round(profit / i.Revenue * 100m, 1)
            });
        }

        var revenue = items.Sum(x => x.Revenue);
        var cost = items.Sum(x => x.Cost);
        table.Rows.Add(new object?[]
        {
            string.Empty, "TOTAL", items.Sum(x => x.Quantity), revenue, cost, revenue - cost,
            revenue == 0 ? 0m : Math.Round((revenue - cost) / revenue * 100m, 1)
        });

        return Output(table, format);
    }

    /// <summary>Purchase orders created in a date range.</summary>
    [HttpGet("purchases")]
    public async Task<IActionResult> Purchases([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? format)
    {
        var (start, end) = DateRange(from, to);

        var orders = await _db.PurchaseOrders.AsNoTracking()
            .Where(p => p.OrderDate >= start && p.OrderDate < end)
            .OrderBy(p => p.OrderDate)
            .Select(p => new
            {
                p.Number,
                p.OrderDate,
                Supplier = p.Supplier!.Name,
                p.Status,
                Lines = p.Lines.Count,
                Total = p.Lines.Sum(l => l.QuantityOrdered * l.UnitCost)
            })
            .ToListAsync();

        var table = NewTable($"Purchase orders {RangeText(start, end)}", "purchases",
            "Order", "Date (UTC)", "Supplier", "Status", "Lines", "Total cost");

        foreach (var o in orders)
            table.Rows.Add(new object?[] { o.Number, o.OrderDate, o.Supplier, o.Status.ToString(), o.Lines, o.Total });

        table.Rows.Add(new object?[]
        {
            "TOTAL (excl. cancelled)", null, null, null, null,
            orders.Where(o => o.Status != PurchaseOrderStatus.Cancelled).Sum(o => o.Total)
        });

        return Output(table, format);
    }

    // ---------------- helpers ----------------

    private static ReportTable NewTable(string title, string fileBase, params string[] columns) => new()
    {
        Title = title,
        FileName = $"{fileBase}-{DateTime.UtcNow:yyyyMMdd}",
        GeneratedAt = DateTime.UtcNow,
        Columns = columns.ToList()
    };

    /// <summary>Inclusive date range -> [start, end). Defaults to the last 30 days.</summary>
    private static (DateTime Start, DateTime End) DateRange(DateTime? from, DateTime? to)
    {
        var end = (to?.Date ?? DateTime.UtcNow.Date).AddDays(1);
        var start = from?.Date ?? end.AddDays(-30);
        return (start, end);
    }

    private static string RangeText(DateTime start, DateTime end) =>
        $"({start:yyyy-MM-dd} to {end.AddDays(-1):yyyy-MM-dd})";

    private IActionResult Output(ReportTable table, string? format)
    {
        switch ((format ?? "json").Trim().ToLowerInvariant())
        {
            case "json":
                return Ok(table);
            case "xlsx":
            case "excel":
                return File(ReportExporter.ToExcel(table),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", table.FileName + ".xlsx");
            case "pdf":
                return File(ReportExporter.ToPdf(table), "application/pdf", table.FileName + ".pdf");
            case "csv":
                return File(ReportExporter.ToCsv(table), "text/csv", table.FileName + ".csv");
            default:
                return Problem400("format must be json, xlsx, pdf or csv.");
        }
    }
}
