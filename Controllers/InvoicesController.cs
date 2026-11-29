using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryApi.Controllers;

/// <summary>Invoices are created by confirming a sales order. Here you read them, print PDFs and record payments.</summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class InvoicesController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly CompanyInfo _company;

    public InvoicesController(AppDbContext db, ICurrentUser user, IOptions<CompanyInfo> company)
    {
        _db = db;
        _user = user;
        _company = company.Value;
    }

    /// <summary>List invoices. Dates filter on the issue date (inclusive).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<InvoiceSummary>>> GetAll(
        [FromQuery] InvoiceStatus? status,
        [FromQuery] int? customerId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] bool overdueOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.Invoices.AsNoTracking().AsQueryable();

        if (status.HasValue) query = query.Where(i => i.Status == status.Value);
        if (customerId.HasValue) query = query.Where(i => i.CustomerId == customerId.Value);
        if (from.HasValue) query = query.Where(i => i.IssueDate >= from.Value.Date);
        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1);
            query = query.Where(i => i.IssueDate < end);
        }
        if (overdueOnly)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            query = query.Where(i => i.DueDate < today
                                     && (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.PartiallyPaid));
        }

        return await query
            .OrderByDescending(i => i.Id)
            .Select(i => new InvoiceSummary
            {
                Id = i.Id,
                Number = i.Number,
                SalesOrderId = i.SalesOrderId,
                CustomerName = i.Customer != null ? i.Customer.Name : null,
                IssueDate = i.IssueDate,
                DueDate = i.DueDate,
                Status = i.Status,
                Total = i.Total,
                AmountPaid = i.AmountPaid
            })
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Get one invoice with lines and payments.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvoiceResponse>> GetById(int id)
    {
        var invoice = await InvoiceQueries.GetAsync(_db, id);
        if (invoice == null) return NotFound();
        return invoice;
    }

    /// <summary>Download the invoice as a PDF.</summary>
    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id)
    {
        var invoice = await InvoiceQueries.GetAsync(_db, id);
        if (invoice == null) return NotFound();

        var bytes = InvoicePdf.Build(invoice, _company);
        return File(bytes, "application/pdf", $"{invoice.Number}.pdf");
    }

    /// <summary>Record a payment. The invoice becomes PartiallyPaid or Paid.</summary>
    [HttpPost("{id:int}/payments")]
    public async Task<ActionResult<InvoiceResponse>> AddPayment(int id, [FromBody] PaymentRequest request)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var rows = await _db.Invoices
            .FromSqlInterpolated($"SELECT * FROM Invoices WHERE Id = {id} FOR UPDATE")
            .ToListAsync();
        var invoice = rows.FirstOrDefault();

        if (invoice == null) return Problem404("Invoice not found.");
        if (invoice.Status == InvoiceStatus.Cancelled) return Problem409("This invoice is cancelled.");
        if (invoice.Status == InvoiceStatus.Paid) return Problem409("This invoice is already fully paid.");

        var amount = Math.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
        var balance = invoice.Total - invoice.AmountPaid;
        if (amount > balance)
            return Problem400($"The payment exceeds the balance due ({balance:N2}).");

        _db.Payments.Add(new Payment
        {
            InvoiceId = id,
            Amount = amount,
            Method = request.Method.Trim(),
            Reference = request.Reference,
            PaidAt = DateTime.UtcNow,
            ReceivedBy = _user.Username
        });

        invoice.AmountPaid += amount;
        invoice.Status = invoice.AmountPaid >= invoice.Total ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await InvoiceQueries.GetAsync(_db, id);
        return response!;
    }
}
