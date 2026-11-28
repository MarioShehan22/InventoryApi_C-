using InventoryApi.Data;
using InventoryApi.Dtos;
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
        var response = new DashboardResponse
        {
            TotalProducts = await _db.Products.CountAsync(),
            TotalCategories = await _db.Categories.CountAsync(),
            TotalSuppliers = await _db.Suppliers.CountAsync(),
            TotalStockValue = await _db.Products.SumAsync(p => p.UnitPrice * p.QuantityInStock),
            LowStockCount = await _db.Products.CountAsync(p => p.QuantityInStock <= p.ReorderLevel),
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
