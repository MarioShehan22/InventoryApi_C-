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
public class SuppliersController : ControllerBase
{
    private readonly AppDbContext _db;

    public SuppliersController(AppDbContext db) => _db = db;

    /// <summary>List all suppliers.</summary>
    [HttpGet]
    public async Task<ActionResult<List<SupplierResponse>>> GetAll()
    {
        var items = await _db.Suppliers
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SupplierResponse
            {
                Id = s.Id,
                Name = s.Name,
                ContactName = s.ContactName,
                Email = s.Email,
                Phone = s.Phone,
                Address = s.Address,
                ProductCount = s.Products.Count
            })
            .ToListAsync();

        return items;
    }

    /// <summary>Get one supplier.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierResponse>> GetById(int id)
    {
        var item = await Query(id);
        if (item == null) return NotFound();
        return item;
    }

    /// <summary>Create a supplier.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<SupplierResponse>> Create([FromBody] SupplierRequest request)
    {
        var supplier = new Supplier
        {
            Name = request.Name.Trim(),
            ContactName = request.ContactName,
            Email = request.Email,
            Phone = request.Phone,
            Address = request.Address
        };
        _db.Suppliers.Add(supplier);
        await _db.SaveChangesAsync();

        var response = await Query(supplier.Id);
        return CreatedAtAction(nameof(GetById), new { id = supplier.Id }, response);
    }

    /// <summary>Update a supplier.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<SupplierResponse>> Update(int id, [FromBody] SupplierRequest request)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return NotFound();

        supplier.Name = request.Name.Trim();
        supplier.ContactName = request.ContactName;
        supplier.Email = request.Email;
        supplier.Phone = request.Phone;
        supplier.Address = request.Address;
        await _db.SaveChangesAsync();

        var response = await Query(id);
        return response!;
    }

    /// <summary>Delete a supplier. Its products are kept and simply lose the supplier link.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var supplier = await _db.Suppliers.FindAsync(id);
        if (supplier == null) return NotFound();

        _db.Suppliers.Remove(supplier);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private Task<SupplierResponse?> Query(int id) =>
        _db.Suppliers
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SupplierResponse
            {
                Id = s.Id,
                Name = s.Name,
                ContactName = s.ContactName,
                Email = s.Email,
                Phone = s.Phone,
                Address = s.Address,
                ProductCount = s.Products.Count
            })
            .FirstOrDefaultAsync();
}
