using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

public class CustomerRequest
{
    [Required, StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [EmailAddress, StringLength(150)]
    public string? Email { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(300)]
    public string? Address { get; set; }

    [StringLength(50)]
    public string? TaxId { get; set; }
}

public class CustomerResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? TaxId { get; set; }
    public DateTime CreatedAt { get; set; }

    public static readonly Expression<Func<Customer, CustomerResponse>> Projection = c => new CustomerResponse
    {
        Id = c.Id,
        Name = c.Name,
        Email = c.Email,
        Phone = c.Phone,
        Address = c.Address,
        TaxId = c.TaxId,
        CreatedAt = c.CreatedAt
    };
}
