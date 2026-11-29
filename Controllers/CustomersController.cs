using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class CustomersController : ApiBase
{
    private readonly AppDbContext _db;

    public CustomersController(AppDbContext db) => _db = db;

    /// <summary>List customers (search by name, email or phone).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<CustomerResponse>>> GetAll(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var query = _db.Customers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Name.Contains(search)
                                     || (c.Email != null && c.Email.Contains(search))
                                     || (c.Phone != null && c.Phone.Contains(search)));

        return await query.OrderBy(c => c.Name).Select(CustomerResponse.Projection).ToPagedAsync(page, pageSize);
    }

    /// <summary>Get one customer.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerResponse>> GetById(int id)
    {
        var item = await _db.Customers.AsNoTracking().Where(c => c.Id == id)
            .Select(CustomerResponse.Projection).FirstOrDefaultAsync();
        if (item == null) return NotFound();
        return item;
    }

    /// <summary>Create a customer (Admin and Staff).</summary>
    [HttpPost]
    public async Task<ActionResult<CustomerResponse>> Create([FromBody] CustomerRequest request)
    {
        var customer = new Customer
        {
            Name = request.Name.Trim(),
            Email = request.Email,
            Phone = request.Phone,
            Address = request.Address,
            TaxId = request.TaxId
        };
        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();

        var response = await _db.Customers.AsNoTracking().Where(c => c.Id == customer.Id)
            .Select(CustomerResponse.Projection).FirstAsync();
        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, response);
    }

    /// <summary>Update a customer (Admin and Staff).</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<CustomerResponse>> Update(int id, [FromBody] CustomerRequest request)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer == null) return NotFound();

        customer.Name = request.Name.Trim();
        customer.Email = request.Email;
        customer.Phone = request.Phone;
        customer.Address = request.Address;
        customer.TaxId = request.TaxId;
        await _db.SaveChangesAsync();

        return await _db.Customers.AsNoTracking().Where(c => c.Id == id)
            .Select(CustomerResponse.Projection).FirstAsync();
    }

    /// <summary>Delete a customer. Existing orders and invoices are kept without a customer link.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer == null) return NotFound();

        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
