using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class StockController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly StockService _stock;

    public StockController(AppDbContext db, StockService stock)
    {
        _db = db;
        _stock = stock;
    }

    /// <summary>List stock movements (newest first) with optional filters and paging.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StockTransactionResponse>>> GetAll(
        [FromQuery] int? productId,
        [FromQuery] StockTransactionType? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.StockTransactions.AsNoTracking().AsQueryable();

        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);
        if (type.HasValue)
            query = query.Where(t => t.Type == type.Value);

        return await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Select(StockTransactionResponse.Projection)
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>
    /// Record a stock movement.
    /// StockIn adds (batch products need a batchNumber), StockOut removes first-expiry-first (409 if not enough),
    /// Adjustment sets the new total (batch products: of the given batch).
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<StockMovementResponse>> Create([FromBody] StockMovementRequest request)
    {
        var type = request.Type!.Value;

        if (type != StockTransactionType.Adjustment && request.Quantity < 1)
        {
            ModelState.AddModelError(nameof(request.Quantity), "Quantity must be at least 1.");
            return ValidationProblem(ModelState);
        }

        if (!await _db.Products.AnyAsync(p => p.Id == request.ProductId))
            return Problem404("Product not found.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        StockMovementResult result;
        if (type == StockTransactionType.StockIn)
            result = await _stock.StockInAsync(request.ProductId, request.Quantity, request.Note,
                request.BatchNumber, request.ExpiryDate, "Manual", null);
        else if (type == StockTransactionType.StockOut)
            result = await _stock.StockOutAsync(request.ProductId, request.Quantity, request.Note, "Manual", null);
        else
            result = await _stock.AdjustAsync(request.ProductId, request.Quantity, request.Note,
                request.BatchNumber, null, "Manual", null);

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = new StockMovementResponse
        {
            TransactionIds = result.Transactions.Select(t => t.Id).ToList(),
            ProductId = result.Product.Id,
            ProductName = result.Product.Name,
            Type = type,
            Quantity = request.Quantity,
            Batches = result.Transactions
                .Where(t => t.Batch != null)
                .Select(t => new BatchAllocation { BatchNumber = t.Batch!.BatchNumber, Quantity = t.Quantity })
                .ToList(),
            NewQuantityInStock = result.NewQuantity,
            CreatedAt = result.Transactions.First().CreatedAt
        };

        return StatusCode(StatusCodes.Status201Created, response);
    }
}
