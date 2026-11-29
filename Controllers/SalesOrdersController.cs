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
/// Sales orders. Drafts do not touch stock. Confirming deducts stock (first-expiry-first-out) and creates the invoice.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class SalesOrdersController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly StockService _stock;
    private readonly ICurrentUser _user;

    public SalesOrdersController(AppDbContext db, StockService stock, ICurrentUser user)
    {
        _db = db;
        _stock = stock;
        _user = user;
    }

    /// <summary>List sales orders.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<SalesOrderSummary>>> GetAll(
        [FromQuery] SalesOrderStatus? status,
        [FromQuery] int? customerId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.SalesOrders.AsNoTracking().AsQueryable();

        if (status.HasValue) query = query.Where(o => o.Status == status.Value);
        if (customerId.HasValue) query = query.Where(o => o.CustomerId == customerId.Value);

        return await query
            .OrderByDescending(o => o.Id)
            .Select(o => new SalesOrderSummary
            {
                Id = o.Id,
                Number = o.Number,
                CustomerId = o.CustomerId,
                CustomerName = o.Customer != null ? o.Customer.Name : null,
                Status = o.Status,
                OrderDate = o.OrderDate,
                LineCount = o.Lines.Count,
                SubTotal = o.Lines.Sum(l => l.Quantity * l.UnitPrice),
                DiscountAmount = o.DiscountAmount,
                TaxRate = o.TaxRate
            })
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Get one sales order with its lines.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SalesOrderResponse>> GetById(int id)
    {
        var response = await LoadResponse(id);
        if (response == null) return NotFound();
        return response;
    }

    /// <summary>Create a Draft sales order (prices default to the product selling price).</summary>
    [HttpPost]
    public async Task<ActionResult<SalesOrderResponse>> Create([FromBody] SalesOrderRequest request)
    {
        var prices = await ValidateAndGetPrices(request);
        if (prices.Problem != null) return prices.Problem;

        var order = new SalesOrder
        {
            Number = DocNumber.Temp(),
            CustomerId = request.CustomerId,
            Status = SalesOrderStatus.Draft,
            OrderDate = DateTime.UtcNow,
            Note = request.Note,
            DiscountAmount = request.DiscountAmount,
            TaxRate = request.TaxRate,
            CreatedBy = _user.Username
        };

        foreach (var line in request.Lines)
            order.Lines.Add(new SalesOrderLine
            {
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice ?? prices.Defaults![line.ProductId]
            });

        _db.SalesOrders.Add(order);
        await _db.SaveChangesAsync();
        order.Number = DocNumber.Final("SO", order.Id);
        await _db.SaveChangesAsync();

        var response = await LoadResponse(order.Id);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, response);
    }

    /// <summary>Replace the customer / lines of a Draft sales order.</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<SalesOrderResponse>> Update(int id, [FromBody] SalesOrderRequest request)
    {
        var prices = await ValidateAndGetPrices(request);
        if (prices.Problem != null) return prices.Problem;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var order = await LockAsync(id);
        if (order == null) return Problem404("Sales order not found.");
        if (order.Status != SalesOrderStatus.Draft)
            return Problem409($"Only Draft orders can be edited (current status: {order.Status}).");

        var oldLines = await _db.SalesOrderLines.Where(l => l.SalesOrderId == id).ToListAsync();
        _db.SalesOrderLines.RemoveRange(oldLines);

        order.CustomerId = request.CustomerId;
        order.Note = request.Note;
        order.DiscountAmount = request.DiscountAmount;
        order.TaxRate = request.TaxRate;

        foreach (var line in request.Lines)
            _db.SalesOrderLines.Add(new SalesOrderLine
            {
                SalesOrderId = id,
                ProductId = line.ProductId,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice ?? prices.Defaults![line.ProductId]
            });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>
    /// Confirm the order: deducts stock (409 if not enough) and creates the invoice.
    /// dueInDays = days until the invoice is due (default 14).
    /// </summary>
    [HttpPost("{id:int}/confirm")]
    public async Task<ActionResult<InvoiceResponse>> Confirm(int id, [FromQuery] int dueInDays = 14)
    {
        dueInDays = Math.Clamp(dueInDays, 0, 365);

        await using var tx = await _db.Database.BeginTransactionAsync();

        var order = await LockAsync(id);
        if (order == null) return Problem404("Sales order not found.");
        if (order.Status != SalesOrderStatus.Draft)
            return Problem409($"Only Draft orders can be confirmed (current status: {order.Status}).");

        await _db.SalesOrderLines.Where(l => l.SalesOrderId == id).LoadAsync();
        if (order.Lines.Count == 0) return Problem400("The order has no lines.");

        foreach (var line in order.Lines)
        {
            var result = await _stock.StockOutAsync(line.ProductId, line.Quantity,
                $"Sale {order.Number}", "SalesOrder", order.Id);
            line.UnitCost = result.Product.CostPrice;
        }

        var subTotal = order.Lines.Sum(l => l.Quantity * l.UnitPrice);
        var tax = Money.Tax(subTotal, order.DiscountAmount, order.TaxRate);

        var invoice = new Invoice
        {
            Number = DocNumber.Temp(),
            SalesOrderId = order.Id,
            CustomerId = order.CustomerId,
            IssueDate = DateTime.UtcNow,
            DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(dueInDays)),
            SubTotal = subTotal,
            DiscountAmount = order.DiscountAmount,
            TaxRate = order.TaxRate,
            TaxAmount = tax,
            Total = Money.Total(subTotal, order.DiscountAmount, order.TaxRate),
            AmountPaid = 0,
            Status = InvoiceStatus.Unpaid,
            CreatedAt = DateTime.UtcNow
        };

        _db.Invoices.Add(invoice);
        order.Status = SalesOrderStatus.Confirmed;
        await _db.SaveChangesAsync();

        invoice.Number = DocNumber.Final("INV", invoice.Id);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await InvoiceQueries.GetAsync(_db, invoice.Id);
        return response!;
    }

    /// <summary>
    /// Cancel an order. Drafts can be cancelled by anyone. A confirmed order can be cancelled by an Admin only
    /// when it has no payments; its stock is put back into the same batches and the invoice is cancelled.
    /// </summary>
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<SalesOrderResponse>> Cancel(int id)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var order = await LockAsync(id);
        if (order == null) return Problem404("Sales order not found.");
        if (order.Status == SalesOrderStatus.Cancelled)
            return Problem409("This order is already cancelled.");

        if (order.Status == SalesOrderStatus.Confirmed)
        {
            if (!User.IsInRole(Roles.Admin)) return Forbid();

            var invoice = await _db.Invoices.FirstOrDefaultAsync(i => i.SalesOrderId == id);
            if (invoice != null && invoice.AmountPaid > 0)
                return Problem409("This order already has payments, so it cannot be cancelled.");

            await _stock.ReverseStockOutAsync("SalesOrder", order.Id, $"Cancelled {order.Number}");
            if (invoice != null) invoice.Status = InvoiceStatus.Cancelled;
        }

        order.Status = SalesOrderStatus.Cancelled;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    // ---------------- helpers ----------------

    private async Task<SalesOrder?> LockAsync(int id)
    {
        var rows = await _db.SalesOrders
            .FromSqlInterpolated($"SELECT * FROM SalesOrders WHERE Id = {id} FOR UPDATE")
            .ToListAsync();
        return rows.FirstOrDefault();
    }

    private async Task<SalesOrderResponse?> LoadResponse(int id)
    {
        var order = await _db.SalesOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Customer)
            .Include(o => o.Invoice)
            .Include(o => o.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(o => o.Id == id);

        return order == null ? null : SalesOrderResponse.From(order);
    }

    private async Task<(ActionResult? Problem, Dictionary<int, decimal>? Defaults)> ValidateAndGetPrices(SalesOrderRequest request)
    {
        if (request.CustomerId.HasValue && !await _db.Customers.AnyAsync(c => c.Id == request.CustomerId.Value))
        {
            ModelState.AddModelError(nameof(request.CustomerId), "Customer does not exist.");
            return (ValidationProblem(ModelState), null);
        }

        var ids = request.Lines.Select(l => l.ProductId).ToList();
        if (ids.Distinct().Count() != ids.Count)
            return (Problem400("Each product may appear only once on an order."), null);

        var defaults = await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.UnitPrice);

        if (defaults.Count != ids.Count)
            return (Problem400("One or more products do not exist."), null);

        var subTotal = request.Lines.Sum(l => l.Quantity * (l.UnitPrice ?? defaults[l.ProductId]));
        if (request.DiscountAmount > subTotal)
            return (Problem400("The discount cannot be larger than the order subtotal."), null);

        return (null, defaults);
    }
}
