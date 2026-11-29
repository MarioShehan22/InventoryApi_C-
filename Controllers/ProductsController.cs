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
public class ProductsController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly StockService _stock;

    public ProductsController(AppDbContext db, StockService stock)
    {
        _db = db;
        _stock = stock;
    }

    /// <summary>List products with search (name, SKU or barcode), filters and paging.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductResponse>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] int? supplierId,
        [FromQuery] bool lowStock = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search) || p.Sku.Contains(search) || p.Barcode == search);
        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);
        if (supplierId.HasValue)
            query = query.Where(p => p.SupplierId == supplierId.Value);
        if (lowStock)
            query = query.Where(p => p.QuantityInStock <= p.ReorderLevel);

        return await query
            .OrderBy(p => p.Name)
            .Select(ProductResponse.Projection)
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Get one product.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductResponse>> GetById(int id)
    {
        var item = await Query(id);
        if (item == null) return NotFound();
        return item;
    }

    /// <summary>Look a product up by its scanned barcode (or SKU).</summary>
    [HttpGet("barcode/{code}")]
    public async Task<ActionResult<ProductResponse>> GetByBarcode(string code)
    {
        var item = await _db.Products
            .AsNoTracking()
            .Where(p => p.Barcode == code || p.Sku == code)
            .Select(ProductResponse.Projection)
            .FirstOrDefaultAsync();

        if (item == null) return Problem404($"No product found for code '{code}'.");
        return item;
    }

    /// <summary>Barcode (Code128) or QR code label as an SVG image. type=barcode|qr</summary>
    [HttpGet("{id:int}/label")]
    public async Task<IActionResult> Label(int id, [FromQuery] string type = "barcode",
        [FromQuery] int width = 300, [FromQuery] int height = 120)
    {
        var product = await _db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new { p.Barcode, p.Sku })
            .FirstOrDefaultAsync();

        if (product == null) return NotFound();

        var qr = type.Equals("qr", StringComparison.OrdinalIgnoreCase);
        var content = string.IsNullOrWhiteSpace(product.Barcode) ? product.Sku : product.Barcode;

        width = Math.Clamp(width, 100, 1000);
        height = qr ? width : Math.Clamp(height, 40, 500);

        return Content(BarcodeService.CreateSvg(content, qr, width, height), "image/svg+xml");
    }

    /// <summary>Assign an auto-generated barcode (INV + 8 digits) to a product that has none.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/barcode/generate")]
    public async Task<ActionResult<ProductResponse>> GenerateBarcode(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(product.Barcode))
            return Problem409("This product already has a barcode.");

        product.Barcode = $"INV{product.Id:D8}";
        await _db.SaveChangesAsync();

        var response = await Query(id);
        return response!;
    }

    /// <summary>Batches of a batch-tracked product (earliest expiry first).</summary>
    [HttpGet("{id:int}/batches")]
    public async Task<ActionResult<List<BatchResponse>>> GetBatches(int id, [FromQuery] bool includeEmpty = false)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == id)) return NotFound();

        var batches = await _db.ProductBatches
            .AsNoTracking()
            .Where(b => b.ProductId == id && (includeEmpty || b.Quantity > 0))
            .OrderBy(b => b.ExpiryDate == null)
            .ThenBy(b => b.ExpiryDate)
            .ToListAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return batches.Select(b => BatchResponse.From(b, today)).ToList();
    }

    /// <summary>Stock movement history of one product.</summary>
    [HttpGet("{id:int}/transactions")]
    public async Task<ActionResult<List<StockTransactionResponse>>> GetTransactions(int id)
    {
        if (!await _db.Products.AnyAsync(p => p.Id == id)) return NotFound();

        var items = await _db.StockTransactions
            .AsNoTracking()
            .Where(t => t.ProductId == id)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Select(StockTransactionResponse.Projection)
            .ToListAsync();

        return items;
    }

    /// <summary>Create a product (optionally with opening stock).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<ProductResponse>> Create([FromBody] ProductCreateRequest request)
    {
        var problem = await ValidateReferences(request, null);
        if (problem != null) return problem;

        if (request.QuantityInStock > 0 && request.TrackBatches && string.IsNullOrWhiteSpace(request.BatchNumber))
        {
            ModelState.AddModelError(nameof(request.BatchNumber), "Batch number is required for the opening stock of a batch-tracked product.");
            return ValidationProblem(ModelState);
        }

        var product = new Product
        {
            Sku = request.Sku.Trim(),
            Barcode = NormalizeBarcode(request.Barcode),
            Name = request.Name.Trim(),
            Description = request.Description,
            CategoryId = request.CategoryId,
            SupplierId = request.SupplierId,
            UnitPrice = request.UnitPrice,
            CostPrice = request.CostPrice,
            ReorderLevel = request.ReorderLevel,
            TrackBatches = request.TrackBatches,
            QuantityInStock = 0,
            CreatedAt = DateTime.UtcNow
        };

        await using var tx = await _db.Database.BeginTransactionAsync();
        _db.Products.Add(product);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Problem409("This SKU or barcode already exists.");
        }

        if (request.QuantityInStock > 0)
        {
            await _stock.StockInAsync(product.Id, request.QuantityInStock, "Opening stock",
                request.BatchNumber, request.ExpiryDate, "Manual", null);
            await _db.SaveChangesAsync();
        }

        await tx.CommitAsync();

        var response = await Query(product.Id);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, response);
    }

    /// <summary>Update the details of a product (not its stock quantity).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<ProductResponse>> Update(int id, [FromBody] ProductUpdateRequest request)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();

        var problem = await ValidateReferences(request, id);
        if (problem != null) return problem;

        if (product.TrackBatches != request.TrackBatches && product.QuantityInStock > 0)
            return Problem409("Batch tracking cannot be changed while the product has stock.",
                "Bring the stock to 0 (adjustment) first, change the setting, then receive the stock again.");

        product.Sku = request.Sku.Trim();
        product.Barcode = NormalizeBarcode(request.Barcode);
        product.Name = request.Name.Trim();
        product.Description = request.Description;
        product.CategoryId = request.CategoryId;
        product.SupplierId = request.SupplierId;
        product.UnitPrice = request.UnitPrice;
        product.CostPrice = request.CostPrice;
        product.ReorderLevel = request.ReorderLevel;
        product.TrackBatches = request.TrackBatches;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Problem409("This SKU or barcode already exists.");
        }

        var response = await Query(id);
        return response!;
    }

    /// <summary>Delete a product, its batches and stock history (not allowed when used in orders).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();

        try
        {
            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Problem409("This product is used in purchase or sales orders and cannot be deleted.");
        }

        return NoContent();
    }

    // ---------------- helpers ----------------

    private static string? NormalizeBarcode(string? barcode) =>
        string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();

    private Task<ProductResponse?> Query(int id) =>
        _db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ProductResponse.Projection)
            .FirstOrDefaultAsync();

    /// <summary>Checks SKU / barcode uniqueness and that the category and supplier exist. Returns null when fine.</summary>
    private async Task<ActionResult?> ValidateReferences(ProductUpdateRequest request, int? currentId)
    {
        var sku = request.Sku.Trim();
        var barcode = NormalizeBarcode(request.Barcode);

        if (await _db.Products.AnyAsync(p => p.Sku == sku && (currentId == null || p.Id != currentId)))
            return Problem409("This SKU already exists.");

        if (barcode != null &&
            await _db.Products.AnyAsync(p => p.Barcode == barcode && (currentId == null || p.Id != currentId)))
            return Problem409("This barcode already exists.");

        if (!await _db.Categories.AnyAsync(c => c.Id == request.CategoryId))
        {
            ModelState.AddModelError(nameof(request.CategoryId), "Category does not exist.");
            return ValidationProblem(ModelState);
        }

        if (request.SupplierId.HasValue && !await _db.Suppliers.AnyAsync(s => s.Id == request.SupplierId.Value))
        {
            ModelState.AddModelError(nameof(request.SupplierId), "Supplier does not exist.");
            return ValidationProblem(ModelState);
        }

        return null;
    }
}
