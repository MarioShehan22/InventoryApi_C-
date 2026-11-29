using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InventoryApi.Services;

/// <summary>
/// Scans for low-stock products and expiring / expired batches, keeps the Alerts table in sync
/// (opens new alerts, auto-resolves alerts whose problem is gone) and notifies by email / Telegram.
/// </summary>
public class AlertService
{
    private readonly AppDbContext _db;
    private readonly AlertOptions _options;
    private readonly NotificationService _notifier;

    public AlertService(AppDbContext db, IOptions<AlertOptions> options, NotificationService notifier)
    {
        _db = db;
        _options = options.Value;
        _notifier = notifier;
    }

    public async Task<AlertCheckResult> RunAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var limit = today.AddDays(Math.Max(_options.ExpiryWarningDays, 0));

        // ---- what should be alerting right now ----
        var desired = new Dictionary<(AlertType Type, int ProductId, int? BatchId), string>();

        var lowStock = await _db.Products
            .AsNoTracking()
            .Where(p => p.QuantityInStock <= p.ReorderLevel)
            .Select(p => new { p.Id, p.Sku, p.Name, p.QuantityInStock, p.ReorderLevel })
            .ToListAsync(ct);

        foreach (var p in lowStock)
            desired[(AlertType.LowStock, p.Id, null)] =
                $"Low stock: {p.Sku} - {p.Name} has {p.QuantityInStock} left (reorder level {p.ReorderLevel}).";

        var batches = await _db.ProductBatches
            .AsNoTracking()
            .Where(b => b.Quantity > 0 && b.ExpiryDate != null && b.ExpiryDate <= limit)
            .Select(b => new
            {
                b.Id,
                b.ProductId,
                b.BatchNumber,
                b.ExpiryDate,
                b.Quantity,
                Sku = b.Product!.Sku,
                Name = b.Product!.Name
            })
            .ToListAsync(ct);

        foreach (var b in batches)
        {
            var expiry = b.ExpiryDate!.Value;
            if (expiry < today)
            {
                desired[(AlertType.Expired, b.ProductId, b.Id)] =
                    $"EXPIRED: batch {b.BatchNumber} of {b.Sku} - {b.Name} expired on {expiry:yyyy-MM-dd} ({b.Quantity} units still in stock).";
            }
            else
            {
                var days = expiry.DayNumber - today.DayNumber;
                desired[(AlertType.ExpiringSoon, b.ProductId, b.Id)] =
                    $"Expiring soon: batch {b.BatchNumber} of {b.Sku} - {b.Name} expires on {expiry:yyyy-MM-dd} ({days} days left, {b.Quantity} units).";
            }
        }

        // ---- sync with the Alerts table ----
        var open = await _db.Alerts.Where(a => a.ResolvedAt == null).ToListAsync(ct);
        var openKeys = new HashSet<(AlertType, int, int?)>();
        var now = DateTime.UtcNow;
        var created = 0;
        var resolved = 0;

        foreach (var alert in open)
        {
            var key = (alert.Type, alert.ProductId, alert.BatchId);
            if (desired.ContainsKey(key) && openKeys.Add(key)) continue;

            alert.ResolvedAt = now;
            resolved++;
        }

        foreach (var (key, message) in desired)
        {
            if (openKeys.Contains(key)) continue;

            _db.Alerts.Add(new Alert
            {
                Type = key.Type,
                ProductId = key.ProductId,
                BatchId = key.BatchId,
                Message = message.Length > 300 ? message[..300] : message,
                CreatedAt = now
            });
            created++;
        }

        await _db.SaveChangesAsync(ct);

        // ---- notify about alerts nobody has been told about yet ----
        var notified = false;
        if (_notifier.AnyChannelEnabled)
        {
            var pending = await _db.Alerts
                .Where(a => a.NotifiedAt == null && a.ResolvedAt == null)
                .OrderBy(a => a.Id)
                .ToListAsync(ct);

            if (pending.Count > 0)
            {
                var lines = pending.Take(50).Select(a => "- " + a.Message).ToList();
                if (pending.Count > 50) lines.Add($"... and {pending.Count - 50} more.");

                notified = await _notifier.SendAsync($"Inventory alerts ({pending.Count})", string.Join("\n", lines), ct);
                if (notified)
                {
                    foreach (var a in pending) a.NotifiedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(ct);
                }
            }
        }

        return new AlertCheckResult
        {
            Created = created,
            Resolved = resolved,
            OpenTotal = await _db.Alerts.CountAsync(a => a.ResolvedAt == null, ct),
            Notified = notified
        };
    }
}
