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
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProductsController(AppDbContext db) => _db = db;

    /// <summary>List products with search, filters and paging.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductResponse>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] int? supplierId,
        [FromQuery] bool lowStock = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Products.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search) || p.Sku.Contains(search));
        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId.Value);
        if (supplierId.HasValue)
            query = query.Where(p => p.SupplierId == supplierId.Value);
        if (lowStock)
            query = query.Where(p => p.QuantityInStock <= p.ReorderLevel);

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(p => p.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ProductResponse.Projection)
            .ToListAsync();

        return new PagedResult<ProductResponse>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    /// <summary>Get one product.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductResponse>> GetById(int id)
    {
        var item = await Query(id);
        if (item == null) return NotFound();
        return item;
    }

    /// <summary>Get the stock movement history of one product.</summary>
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

        var product = new Product
        {
            Sku = request.Sku.Trim(),
            Name = request.Name.Trim(),
            Description = request.Description,
            CategoryId = request.CategoryId,
            SupplierId = request.SupplierId,
            UnitPrice = request.UnitPrice,
            ReorderLevel = request.ReorderLevel,
            QuantityInStock = request.QuantityInStock,
            CreatedAt = DateTime.UtcNow
        };

        if (request.QuantityInStock > 0)
        {
            product.Transactions.Add(new StockTransaction
            {
                Type = StockTransactionType.StockIn,
                Quantity = request.QuantityInStock,
                Note = "Opening stock",
                CreatedAt = DateTime.UtcNow
            });
        }

        _db.Products.Add(product);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new ProblemDetails { Title = "This SKU already exists.", Status = 409 });
        }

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

        product.Sku = request.Sku.Trim();
        product.Name = request.Name.Trim();
        product.Description = request.Description;
        product.CategoryId = request.CategoryId;
        product.SupplierId = request.SupplierId;
        product.UnitPrice = request.UnitPrice;
        product.ReorderLevel = request.ReorderLevel;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Conflict(new ProblemDetails { Title = "This SKU already exists.", Status = 409 });
        }

        var response = await Query(id);
        return response!;
    }

    /// <summary>Delete a product and its stock history.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _db.Products.FindAsync(id);
        if (product == null) return NotFound();

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private Task<ProductResponse?> Query(int id) =>
        _db.Products
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(ProductResponse.Projection)
            .FirstOrDefaultAsync();

    /// <summary>Checks SKU uniqueness and that the category and supplier exist. Returns null when everything is fine.</summary>
    private async Task<ActionResult?> ValidateReferences(ProductUpdateRequest request, int? currentId)
    {
        var sku = request.Sku.Trim();

        if (await _db.Products.AnyAsync(p => p.Sku == sku && (currentId == null || p.Id != currentId)))
            return Conflict(new ProblemDetails { Title = "This SKU already exists.", Status = 409 });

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
