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
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public CategoriesController(AppDbContext db) => _db = db;

    /// <summary>List all categories.</summary>
    [HttpGet]
    public async Task<ActionResult<List<CategoryResponse>>> GetAll()
    {
        var items = await _db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryResponse
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                ProductCount = c.Products.Count
            })
            .ToListAsync();

        return items;
    }

    /// <summary>Get one category.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CategoryResponse>> GetById(int id)
    {
        var item = await Query(id);
        if (item == null) return NotFound();
        return item;
    }

    /// <summary>Create a category.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<CategoryResponse>> Create([FromBody] CategoryRequest request)
    {
        var name = request.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name == name))
            return Conflict(new ProblemDetails { Title = "A category with this name already exists.", Status = 409 });

        var category = new Category { Name = name, Description = request.Description };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var response = await Query(category.Id);
        return CreatedAtAction(nameof(GetById), new { id = category.Id }, response);
    }

    /// <summary>Update a category.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<CategoryResponse>> Update(int id, [FromBody] CategoryRequest request)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return NotFound();

        var name = request.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name == name && c.Id != id))
            return Conflict(new ProblemDetails { Title = "A category with this name already exists.", Status = 409 });

        category.Name = name;
        category.Description = request.Description;
        await _db.SaveChangesAsync();

        var response = await Query(id);
        return response!;
    }

    /// <summary>Delete a category (only if it has no products).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category == null) return NotFound();

        if (await _db.Products.AnyAsync(p => p.CategoryId == id))
            return Conflict(new ProblemDetails { Title = "Cannot delete a category that still has products.", Status = 409 });

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private Task<CategoryResponse?> Query(int id) =>
        _db.Categories
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CategoryResponse
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                ProductCount = c.Products.Count
            })
            .FirstOrDefaultAsync();
}
