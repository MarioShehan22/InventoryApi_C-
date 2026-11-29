using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

/// <summary>
/// Stock-take mode: start a count (snapshot of expected quantities), enter counted quantities,
/// then complete it to turn the differences into stock adjustments.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class StockTakesController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly StockService _stock;
    private readonly ICurrentUser _user;

    public StockTakesController(AppDbContext db, StockService stock, ICurrentUser user)
    {
        _db = db;
        _stock = stock;
        _user = user;
    }

    /// <summary>List stock takes.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StockTakeSummary>>> GetAll(
        [FromQuery] StockTakeStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.StockTakes.AsNoTracking().AsQueryable();
        if (status.HasValue) query = query.Where(t => t.Status == status.Value);

        return await query
            .OrderByDescending(t => t.Id)
            .Select(t => new StockTakeSummary
            {
                Id = t.Id,
                Number = t.Number,
                Status = t.Status,
                Note = t.Note,
                CreatedBy = t.CreatedBy,
                CreatedAt = t.CreatedAt,
                CompletedAt = t.CompletedAt,
                LineCount = t.Lines.Count,
                CountedCount = t.Lines.Count(l => l.CountedQuantity != null)
            })
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Get a stock take with all its count lines.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<StockTakeResponse>> GetById(int id)
    {
        var response = await LoadResponse(id);
        if (response == null) return NotFound();
        return response;
    }

    /// <summary>Start a stock take. Snapshots the expected quantities (one line per product, or per batch for batch products).</summary>
    [HttpPost]
    public async Task<ActionResult<StockTakeResponse>> Create([FromBody] StockTakeCreateRequest request)
    {
        var query = _db.Products.AsNoTracking().AsQueryable();

        if (request.CategoryId.HasValue)
            query = query.Where(p => p.CategoryId == request.CategoryId.Value);

        if (request.ProductIds is { Count: > 0 })
        {
            var ids = request.ProductIds;
            query = query.Where(p => ids.Contains(p.Id));
        }

        var products = await query.OrderBy(p => p.Name).ToListAsync();
        if (products.Count == 0) return Problem400("No products match the selection.");

        var trackedIds = products.Where(p => p.TrackBatches).Select(p => p.Id).ToList();
        var batches = trackedIds.Count == 0
            ? new List<ProductBatch>()
            : await _db.ProductBatches.AsNoTracking()
                .Where(b => trackedIds.Contains(b.ProductId) && b.Quantity > 0)
                .OrderBy(b => b.ExpiryDate)
                .ToListAsync();

        var take = new StockTake
        {
            Number = DocNumber.Temp(),
            Status = StockTakeStatus.Open,
            Note = request.Note,
            CreatedBy = _user.Username
        };

        foreach (var product in products)
        {
            if (!product.TrackBatches)
            {
                take.Lines.Add(new StockTakeLine { ProductId = product.Id, SystemQuantity = product.QuantityInStock });
                continue;
            }

            foreach (var batch in batches.Where(b => b.ProductId == product.Id))
                take.Lines.Add(new StockTakeLine { ProductId = product.Id, BatchId = batch.Id, SystemQuantity = batch.Quantity });
        }

        if (take.Lines.Count == 0) return Problem400("Nothing to count: the selected products have no batches with stock.");

        _db.StockTakes.Add(take);
        await _db.SaveChangesAsync();
        take.Number = DocNumber.Final("ST", take.Id);
        await _db.SaveChangesAsync();

        var response = await LoadResponse(take.Id);
        return CreatedAtAction(nameof(GetById), new { id = take.Id }, response);
    }

    /// <summary>Enter (or correct) counted quantities. Can be called many times while the stock take is Open.</summary>
    [HttpPut("{id:int}/counts")]
    public async Task<ActionResult<StockTakeResponse>> SaveCounts(int id, [FromBody] StockTakeCountsRequest request)
    {
        var take = await _db.StockTakes.Include(t => t.Lines).FirstOrDefaultAsync(t => t.Id == id);
        if (take == null) return Problem404("Stock take not found.");
        if (take.Status != StockTakeStatus.Open)
            return Problem409($"Counts can only be entered while the stock take is Open (current status: {take.Status}).");

        foreach (var entry in request.Counts)
        {
            var line = take.Lines.FirstOrDefault(l => l.Id == entry.LineId);
            if (line == null) return Problem400($"Line {entry.LineId} does not belong to this stock take.");
            line.CountedQuantity = entry.CountedQuantity;
        }

        await _db.SaveChangesAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>
    /// Complete the stock take (Admin): every counted line that differs from the expected quantity becomes a stock Adjustment.
    /// Lines that were not counted are left untouched. Pause stock movements while counting for exact results.
    /// </summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/complete")]
    public async Task<ActionResult<StockTakeResponse>> Complete(int id)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var rows = await _db.StockTakes
            .FromSqlInterpolated($"SELECT * FROM StockTakes WHERE Id = {id} FOR UPDATE")
            .ToListAsync();
        var take = rows.FirstOrDefault();

        if (take == null) return Problem404("Stock take not found.");
        if (take.Status != StockTakeStatus.Open)
            return Problem409($"This stock take is already {take.Status}.");

        await _db.StockTakeLines.Where(l => l.StockTakeId == id).LoadAsync();

        var counted = take.Lines.Where(l => l.CountedQuantity.HasValue).ToList();
        if (counted.Count == 0) return Problem400("Enter at least one counted quantity before completing.");

        foreach (var line in counted)
        {
            line.Variance = line.CountedQuantity!.Value - line.SystemQuantity;
            if (line.Variance == 0) continue;

            await _stock.AdjustAsync(line.ProductId, line.CountedQuantity.Value,
                $"Stock take {take.Number}", null, line.BatchId, "StockTake", take.Id);
        }

        take.Status = StockTakeStatus.Completed;
        take.CompletedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>Cancel an Open stock take without changing any stock.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<StockTakeResponse>> Cancel(int id)
    {
        var take = await _db.StockTakes.FindAsync(id);
        if (take == null) return Problem404("Stock take not found.");
        if (take.Status != StockTakeStatus.Open)
            return Problem409($"This stock take is already {take.Status}.");

        take.Status = StockTakeStatus.Cancelled;
        await _db.SaveChangesAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    private async Task<StockTakeResponse?> LoadResponse(int id)
    {
        var take = await _db.StockTakes
            .AsNoTracking()
            .AsSplitQuery()
            .Include(t => t.Lines).ThenInclude(l => l.Product)
            .Include(t => t.Lines).ThenInclude(l => l.Batch)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (take == null) return null;

        var lines = take.Lines.OrderBy(l => l.Product!.Name).ThenBy(l => l.Id).Select(l => new StockTakeLineResponse
        {
            Id = l.Id,
            ProductId = l.ProductId,
            ProductSku = l.Product?.Sku ?? string.Empty,
            ProductName = l.Product?.Name ?? string.Empty,
            BatchId = l.BatchId,
            BatchNumber = l.Batch?.BatchNumber,
            ExpiryDate = l.Batch?.ExpiryDate,
            SystemQuantity = l.SystemQuantity,
            CountedQuantity = l.CountedQuantity,
            Variance = l.Variance ?? (l.CountedQuantity.HasValue ? l.CountedQuantity.Value - l.SystemQuantity : (int?)null)
        }).ToList();

        return new StockTakeResponse
        {
            Id = take.Id,
            Number = take.Number,
            Status = take.Status,
            Note = take.Note,
            CreatedBy = take.CreatedBy,
            CreatedAt = take.CreatedAt,
            CompletedAt = take.CompletedAt,
            LineCount = lines.Count,
            CountedCount = lines.Count(l => l.CountedQuantity.HasValue),
            TotalVariance = lines.Sum(l => l.Variance ?? 0),
            Lines = lines
        };
    }
}
