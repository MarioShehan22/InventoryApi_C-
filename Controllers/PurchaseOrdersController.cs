using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using InventoryApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

public class LowStockOrdersResult
{
    public List<PurchaseOrderSummary> CreatedOrders { get; set; } = new();
    public List<string> SkippedProductsWithoutSupplier { get; set; } = new();
}

/// <summary>
/// Purchase orders. Create/edit/order/cancel = Admin. Receiving goods (which adds stock) = Admin and Staff.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class PurchaseOrdersController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly StockService _stock;
    private readonly ICurrentUser _user;

    public PurchaseOrdersController(AppDbContext db, StockService stock, ICurrentUser user)
    {
        _db = db;
        _stock = stock;
        _user = user;
    }

    /// <summary>List purchase orders.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<PurchaseOrderSummary>>> GetAll(
        [FromQuery] PurchaseOrderStatus? status,
        [FromQuery] int? supplierId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.PurchaseOrders.AsNoTracking().AsQueryable();

        if (status.HasValue) query = query.Where(p => p.Status == status.Value);
        if (supplierId.HasValue) query = query.Where(p => p.SupplierId == supplierId.Value);

        return await query
            .OrderByDescending(p => p.Id)
            .Select(p => new PurchaseOrderSummary
            {
                Id = p.Id,
                Number = p.Number,
                SupplierId = p.SupplierId,
                SupplierName = p.Supplier!.Name,
                Status = p.Status,
                OrderDate = p.OrderDate,
                ExpectedDate = p.ExpectedDate,
                LineCount = p.Lines.Count,
                TotalCost = p.Lines.Sum(l => l.QuantityOrdered * l.UnitCost)
            })
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Get one purchase order with its lines.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PurchaseOrderResponse>> GetById(int id)
    {
        var response = await LoadResponse(id);
        if (response == null) return NotFound();
        return response;
    }

    /// <summary>Create a draft purchase order.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<PurchaseOrderResponse>> Create([FromBody] PurchaseOrderRequest request)
    {
        var problem = await ValidateRequest(request);
        if (problem != null) return problem;

        var ids = request.Lines.Select(l => l.ProductId).ToList();
        var costs = await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.CostPrice);

        var po = new PurchaseOrder
        {
            Number = DocNumber.Temp(),
            SupplierId = request.SupplierId,
            Status = PurchaseOrderStatus.Draft,
            OrderDate = DateTime.UtcNow,
            ExpectedDate = request.ExpectedDate,
            Note = request.Note,
            CreatedBy = _user.Username
        };

        foreach (var line in request.Lines)
            po.Lines.Add(new PurchaseOrderLine
            {
                ProductId = line.ProductId,
                QuantityOrdered = line.QuantityOrdered,
                UnitCost = line.UnitCost ?? costs[line.ProductId]
            });

        _db.PurchaseOrders.Add(po);
        await _db.SaveChangesAsync();
        po.Number = DocNumber.Final("PO", po.Id);
        await _db.SaveChangesAsync();

        var response = await LoadResponse(po.Id);
        return CreatedAtAction(nameof(GetById), new { id = po.Id }, response);
    }

    /// <summary>Replace the supplier / lines of a Draft purchase order.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<PurchaseOrderResponse>> Update(int id, [FromBody] PurchaseOrderRequest request)
    {
        var problem = await ValidateRequest(request);
        if (problem != null) return problem;

        await using var tx = await _db.Database.BeginTransactionAsync();

        var po = await LockAsync(id);
        if (po == null) return Problem404("Purchase order not found.");
        if (po.Status != PurchaseOrderStatus.Draft)
            return Problem409($"Only Draft orders can be edited (current status: {po.Status}).");

        var ids = request.Lines.Select(l => l.ProductId).ToList();
        var costs = await _db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.CostPrice);

        var oldLines = await _db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == id).ToListAsync();
        _db.PurchaseOrderLines.RemoveRange(oldLines);

        po.SupplierId = request.SupplierId;
        po.ExpectedDate = request.ExpectedDate;
        po.Note = request.Note;

        foreach (var line in request.Lines)
            _db.PurchaseOrderLines.Add(new PurchaseOrderLine
            {
                PurchaseOrderId = id,
                ProductId = line.ProductId,
                QuantityOrdered = line.QuantityOrdered,
                UnitCost = line.UnitCost ?? costs[line.ProductId]
            });

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>Mark a Draft order as Ordered (sent to the supplier).</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/order")]
    public async Task<ActionResult<PurchaseOrderResponse>> MarkOrdered(int id)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var po = await LockAsync(id);
        if (po == null) return Problem404("Purchase order not found.");
        if (po.Status != PurchaseOrderStatus.Draft)
            return Problem409($"Only Draft orders can be sent (current status: {po.Status}).");

        po.Status = PurchaseOrderStatus.Ordered;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>
    /// Receive goods: adds the received quantities to stock (batch products need batchNumber and optionally expiryDate)
    /// and moves the order to PartiallyReceived or Received.
    /// </summary>
    [HttpPost("{id:int}/receive")]
    public async Task<ActionResult<PurchaseOrderResponse>> Receive(int id, [FromBody] ReceiveRequest request)
    {
        if (request.Lines.GroupBy(l => l.LineId).Any(g => g.Count() > 1))
            return Problem400("Each order line may appear only once in a receipt.");

        await using var tx = await _db.Database.BeginTransactionAsync();

        var po = await LockAsync(id);
        if (po == null) return Problem404("Purchase order not found.");
        if (po.Status != PurchaseOrderStatus.Ordered && po.Status != PurchaseOrderStatus.PartiallyReceived)
            return Problem409($"Goods can only be received on Ordered orders (current status: {po.Status}).");

        await _db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == id).LoadAsync();

        foreach (var received in request.Lines)
        {
            var line = po.Lines.FirstOrDefault(l => l.Id == received.LineId);
            if (line == null)
                return Problem400($"Line {received.LineId} does not belong to this purchase order.");

            var remaining = line.QuantityOrdered - line.QuantityReceived;
            if (received.Quantity > remaining)
                return Problem400($"Line {received.LineId}: receiving {received.Quantity} but only {remaining} remain.");

            var result = await _stock.StockInAsync(line.ProductId, received.Quantity,
                request.Note ?? $"Received against {po.Number}",
                received.BatchNumber, received.ExpiryDate, "PurchaseOrder", po.Id);

            result.Product.CostPrice = line.UnitCost;   // latest purchase cost
            line.QuantityReceived += received.Quantity;
        }

        po.Status = po.Lines.All(l => l.QuantityReceived >= l.QuantityOrdered)
            ? PurchaseOrderStatus.Received
            : PurchaseOrderStatus.PartiallyReceived;

        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>Cancel an order that has not received any goods.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<PurchaseOrderResponse>> Cancel(int id)
    {
        await using var tx = await _db.Database.BeginTransactionAsync();

        var po = await LockAsync(id);
        if (po == null) return Problem404("Purchase order not found.");
        if (po.Status == PurchaseOrderStatus.Received || po.Status == PurchaseOrderStatus.Cancelled)
            return Problem409($"A {po.Status} order cannot be cancelled.");

        await _db.PurchaseOrderLines.Where(l => l.PurchaseOrderId == id).LoadAsync();
        if (po.Lines.Any(l => l.QuantityReceived > 0))
            return Problem409("Goods were already received on this order, so it cannot be cancelled.");

        po.Status = PurchaseOrderStatus.Cancelled;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        var response = await LoadResponse(id);
        return response!;
    }

    /// <summary>
    /// Create Draft purchase orders (one per supplier) for every low-stock product that is not already on an open order.
    /// Suggested quantity = 2 x reorder level - current stock.
    /// </summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("from-low-stock")]
    public async Task<ActionResult<LowStockOrdersResult>> FromLowStock()
    {
        var onOpenOrders = await _db.PurchaseOrderLines
            .Where(l => l.PurchaseOrder!.Status == PurchaseOrderStatus.Draft
                        || l.PurchaseOrder.Status == PurchaseOrderStatus.Ordered
                        || l.PurchaseOrder.Status == PurchaseOrderStatus.PartiallyReceived)
            .Select(l => l.ProductId)
            .Distinct()
            .ToListAsync();

        var lowStock = await _db.Products
            .AsNoTracking()
            .Where(p => p.QuantityInStock <= p.ReorderLevel && !onOpenOrders.Contains(p.Id))
            .OrderBy(p => p.Name)
            .ToListAsync();

        var result = new LowStockOrdersResult
        {
            SkippedProductsWithoutSupplier = lowStock.Where(p => p.SupplierId == null).Select(p => p.Sku).ToList()
        };

        var supplierNames = await _db.Suppliers.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.Name);

        foreach (var group in lowStock.Where(p => p.SupplierId != null).GroupBy(p => p.SupplierId!.Value))
        {
            var po = new PurchaseOrder
            {
                Number = DocNumber.Temp(),
                SupplierId = group.Key,
                Status = PurchaseOrderStatus.Draft,
                Note = "Auto-generated from low-stock products",
                CreatedBy = _user.Username
            };

            foreach (var product in group)
                po.Lines.Add(new PurchaseOrderLine
                {
                    ProductId = product.Id,
                    QuantityOrdered = Math.Max(product.ReorderLevel * 2 - product.QuantityInStock, 1),
                    UnitCost = product.CostPrice
                });

            _db.PurchaseOrders.Add(po);
            await _db.SaveChangesAsync();
            po.Number = DocNumber.Final("PO", po.Id);
            await _db.SaveChangesAsync();

            result.CreatedOrders.Add(new PurchaseOrderSummary
            {
                Id = po.Id,
                Number = po.Number,
                SupplierId = po.SupplierId,
                SupplierName = supplierNames.GetValueOrDefault(po.SupplierId, string.Empty),
                Status = po.Status,
                OrderDate = po.OrderDate,
                LineCount = po.Lines.Count,
                TotalCost = po.Lines.Sum(l => l.QuantityOrdered * l.UnitCost)
            });
        }

        return result;
    }

    // ---------------- helpers ----------------

    private async Task<PurchaseOrder?> LockAsync(int id)
    {
        var rows = await _db.PurchaseOrders
            .FromSqlInterpolated($"SELECT * FROM PurchaseOrders WHERE Id = {id} FOR UPDATE")
            .ToListAsync();
        return rows.FirstOrDefault();
    }

    private async Task<PurchaseOrderResponse?> LoadResponse(int id)
    {
        var po = await _db.PurchaseOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Supplier)
            .Include(p => p.Lines).ThenInclude(l => l.Product)
            .FirstOrDefaultAsync(p => p.Id == id);

        return po == null ? null : PurchaseOrderResponse.From(po);
    }

    private async Task<ActionResult?> ValidateRequest(PurchaseOrderRequest request)
    {
        if (!await _db.Suppliers.AnyAsync(s => s.Id == request.SupplierId))
        {
            ModelState.AddModelError(nameof(request.SupplierId), "Supplier does not exist.");
            return ValidationProblem(ModelState);
        }

        var ids = request.Lines.Select(l => l.ProductId).ToList();
        if (ids.Distinct().Count() != ids.Count)
            return Problem400("Each product may appear only once on an order.");

        if (await _db.Products.CountAsync(p => ids.Contains(p.Id)) != ids.Count)
            return Problem400("One or more products do not exist.");

        return null;
    }
}
