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
public class StockController : ControllerBase
{
    private readonly AppDbContext _db;

    public StockController(AppDbContext db) => _db = db;

    /// <summary>List stock movements (newest first) with optional filters and paging.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StockTransactionResponse>>> GetAll(
        [FromQuery] int? productId,
        [FromQuery] StockTransactionType? type,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.StockTransactions.AsNoTracking().AsQueryable();

        if (productId.HasValue)
            query = query.Where(t => t.ProductId == productId.Value);
        if (type.HasValue)
            query = query.Where(t => t.Type == type.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(StockTransactionResponse.Projection)
            .ToListAsync();

        return new PagedResult<StockTransactionResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    /// <summary>
    /// Record a stock movement.
    /// StockIn adds, StockOut removes (409 if not enough stock),
    /// Adjustment sets the quantity to the new total you send.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<StockMovementResponse>> Create([FromBody] StockMovementRequest request)
    {
        var type = request.Type!.Value;
        var qty = request.Quantity;

        if (type != StockTransactionType.Adjustment && qty < 1)
        {
            ModelState.AddModelError(nameof(request.Quantity), "Quantity must be at least 1.");
            return ValidationProblem(ModelState);
        }

        var product = await _db.Products
            .AsNoTracking()
            .Where(p => p.Id == request.ProductId)
            .Select(p => new { p.Id, p.Name })
            .FirstOrDefaultAsync();

        if (product == null)
            return NotFound(new ProblemDetails { Title = "Product not found.", Status = 404 });

        await using var tx = await _db.Database.BeginTransactionAsync();

        // Atomic UPDATE statements, so two simultaneous requests can never oversell stock.
        if (type == StockTransactionType.StockIn)
        {
            await _db.Products
                .Where(p => p.Id == request.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.QuantityInStock, p => p.QuantityInStock + qty));
        }
        else if (type == StockTransactionType.StockOut)
        {
            var affected = await _db.Products
                .Where(p => p.Id == request.ProductId && p.QuantityInStock >= qty)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.QuantityInStock, p => p.QuantityInStock - qty));

            if (affected == 0)
            {
                var available = await _db.Products
                    .Where(p => p.Id == request.ProductId)
                    .Select(p => p.QuantityInStock)
                    .FirstAsync();

                return Conflict(new ProblemDetails
                {
                    Title = "Not enough stock.",
                    Detail = $"Requested {qty}, but only {available} available.",
                    Status = 409
                });
            }
        }
        else
        {
            await _db.Products
                .Where(p => p.Id == request.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.QuantityInStock, qty));
        }

        var transaction = new StockTransaction
        {
            ProductId = request.ProductId,
            Type = type,
            Quantity = qty,
            Note = request.Note,
            CreatedAt = DateTime.UtcNow
        };
        _db.StockTransactions.Add(transaction);
        await _db.SaveChangesAsync();

        var newQty = await _db.Products
            .Where(p => p.Id == request.ProductId)
            .Select(p => p.QuantityInStock)
            .FirstAsync();

        await tx.CommitAsync();

        var response = new StockMovementResponse
        {
            TransactionId = transaction.Id,
            ProductId = product.Id,
            ProductName = product.Name,
            Type = type,
            Quantity = qty,
            NewQuantityInStock = newQty,
            CreatedAt = transaction.CreatedAt
        };

        return StatusCode(StatusCodes.Status201Created, response);
    }
}
