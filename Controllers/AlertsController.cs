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
/// Low-stock and expiry alerts. They are created automatically on a schedule (see Alerts settings),
/// sent by email / Telegram when configured, and resolve themselves when the problem is fixed.
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public class AlertsController : ApiBase
{
    private readonly AppDbContext _db;
    private readonly AlertService _alerts;
    private readonly ICurrentUser _user;

    public AlertsController(AppDbContext db, AlertService alerts, ICurrentUser user)
    {
        _db = db;
        _alerts = alerts;
        _user = user;
    }

    /// <summary>List alerts. status = open (default) | unacknowledged | resolved | all</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AlertResponse>>> GetAll(
        [FromQuery] string status = "open",
        [FromQuery] AlertType? type = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.Alerts.AsNoTracking().AsQueryable();

        switch (status.ToLowerInvariant())
        {
            case "open":
                query = query.Where(a => a.ResolvedAt == null);
                break;
            case "unacknowledged":
                query = query.Where(a => a.ResolvedAt == null && a.AcknowledgedAt == null);
                break;
            case "resolved":
                query = query.Where(a => a.ResolvedAt != null);
                break;
            case "all":
                break;
            default:
                return Problem400("status must be open, unacknowledged, resolved or all.");
        }

        if (type.HasValue) query = query.Where(a => a.Type == type.Value);

        return await query
            .OrderByDescending(a => a.Id)
            .Select(a => new AlertResponse
            {
                Id = a.Id,
                Type = a.Type,
                ProductId = a.ProductId,
                ProductSku = a.Product!.Sku,
                ProductName = a.Product.Name,
                BatchId = a.BatchId,
                BatchNumber = a.Batch != null ? a.Batch.BatchNumber : null,
                Message = a.Message,
                CreatedAt = a.CreatedAt,
                NotifiedAt = a.NotifiedAt,
                AcknowledgedAt = a.AcknowledgedAt,
                AcknowledgedBy = a.AcknowledgedBy,
                ResolvedAt = a.ResolvedAt
            })
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Counts of open alerts by type.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<object>> Summary()
    {
        var open = _db.Alerts.AsNoTracking().Where(a => a.ResolvedAt == null);

        return new
        {
            Open = await open.CountAsync(),
            Unacknowledged = await open.CountAsync(a => a.AcknowledgedAt == null),
            LowStock = await open.CountAsync(a => a.Type == AlertType.LowStock),
            ExpiringSoon = await open.CountAsync(a => a.Type == AlertType.ExpiringSoon),
            Expired = await open.CountAsync(a => a.Type == AlertType.Expired)
        };
    }

    /// <summary>Mark an alert as seen.</summary>
    [HttpPost("{id:int}/acknowledge")]
    public async Task<IActionResult> Acknowledge(int id)
    {
        var alert = await _db.Alerts.FindAsync(id);
        if (alert == null) return NotFound();

        alert.AcknowledgedAt ??= DateTime.UtcNow;
        alert.AcknowledgedBy ??= _user.Username;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Run the low-stock / expiry check right now (Admin) and send notifications.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("check-now")]
    public async Task<ActionResult<AlertCheckResult>> CheckNow(CancellationToken ct)
    {
        return await _alerts.RunAsync(ct);
    }
}
