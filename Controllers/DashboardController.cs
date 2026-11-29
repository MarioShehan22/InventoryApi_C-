using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db) => _db = db;

    /// <summary>Summary numbers, low-stock products and recent stock movements.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardResponse>> Get()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var soon = today.AddDays(30);
        var since = DateTime.UtcNow.AddDays(-30);

        var response = new DashboardResponse
        {
            TotalProducts = await _db.Products.CountAsync(),
            TotalCategories = await _db.Categories.CountAsync(),
            TotalSuppliers = await _db.Suppliers.CountAsync(),
            TotalCustomers = await _db.Customers.CountAsync(),
            TotalStockValue = await _db.Products.SumAsync(p => p.CostPrice * p.QuantityInStock),
            LowStockCount = await _db.Products.CountAsync(p => p.QuantityInStock <= p.ReorderLevel),
            OpenAlerts = await _db.Alerts.CountAsync(a => a.ResolvedAt == null),
            ExpiringSoonBatches = await _db.ProductBatches.CountAsync(b =>
                b.Quantity > 0 && b.ExpiryDate != null && b.ExpiryDate >= today && b.ExpiryDate <= soon),
            OpenPurchaseOrders = await _db.PurchaseOrders.CountAsync(p =>
                p.Status == PurchaseOrderStatus.Ordered || p.Status == PurchaseOrderStatus.PartiallyReceived),
            UnpaidInvoices = await _db.Invoices.CountAsync(i =>
                i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.PartiallyPaid),
            OutstandingAmount = await _db.Invoices
                .Where(i => i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.PartiallyPaid)
                .SumAsync(i => i.Total - i.AmountPaid),
            SalesLast30Days = await _db.Invoices
                .Where(i => i.Status != InvoiceStatus.Cancelled && i.IssueDate >= since)
                .SumAsync(i => i.Total),
            LowStockProducts = await _db.Products
                .AsNoTracking()
                .Where(p => p.QuantityInStock <= p.ReorderLevel)
                .OrderBy(p => p.QuantityInStock)
                .Take(10)
                .Select(ProductResponse.Projection)
                .ToListAsync(),
            RecentTransactions = await _db.StockTransactions
                .AsNoTracking()
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => t.Id)
                .Take(8)
                .Select(StockTransactionResponse.Projection)
                .ToListAsync()
        };

        return response;
    }
}
