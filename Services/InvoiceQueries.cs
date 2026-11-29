using InventoryApi.Data;
using InventoryApi.Dtos;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Services;

public static class InvoiceQueries
{
    public static async Task<InvoiceResponse?> GetAsync(AppDbContext db, int id)
    {
        var invoice = await db.Invoices
            .AsNoTracking()
            .AsSplitQuery()
            .Include(i => i.Customer)
            .Include(i => i.Payments)
            .Include(i => i.SalesOrder).ThenInclude(o => o!.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(i => i.Id == id);

        if (invoice == null) return null;

        return new InvoiceResponse
        {
            Id = invoice.Id,
            Number = invoice.Number,
            SalesOrderId = invoice.SalesOrderId,
            SalesOrderNumber = invoice.SalesOrder?.Number ?? string.Empty,
            Customer = invoice.Customer == null ? null : new InvoiceCustomer
            {
                Id = invoice.Customer.Id,
                Name = invoice.Customer.Name,
                Email = invoice.Customer.Email,
                Phone = invoice.Customer.Phone,
                Address = invoice.Customer.Address,
                TaxId = invoice.Customer.TaxId
            },
            IssueDate = invoice.IssueDate,
            DueDate = invoice.DueDate,
            Status = invoice.Status,
            SubTotal = invoice.SubTotal,
            DiscountAmount = invoice.DiscountAmount,
            TaxRate = invoice.TaxRate,
            TaxAmount = invoice.TaxAmount,
            Total = invoice.Total,
            AmountPaid = invoice.AmountPaid,
            Lines = (invoice.SalesOrder?.Lines ?? new()).OrderBy(l => l.Id).Select(l => new InvoiceLineResponse
            {
                ProductSku = l.Product?.Sku ?? string.Empty,
                ProductName = l.Product?.Name ?? string.Empty,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                LineTotal = l.Quantity * l.UnitPrice
            }).ToList(),
            Payments = invoice.Payments.OrderBy(p => p.PaidAt).Select(p => new PaymentResponse
            {
                Id = p.Id,
                Amount = p.Amount,
                Method = p.Method,
                Reference = p.Reference,
                PaidAt = p.PaidAt,
                ReceivedBy = p.ReceivedBy
            }).ToList()
        };
    }
}
