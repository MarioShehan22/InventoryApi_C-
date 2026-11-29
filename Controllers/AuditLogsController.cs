using InventoryApi.Data;
using InventoryApi.Dtos;
using InventoryApi.Extensions;
using InventoryApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Controllers;

/// <summary>Who changed what and when. Admin only.</summary>
[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api/audit-logs")]
public class AuditLogsController : ApiBase
{
    private readonly AppDbContext _db;

    public AuditLogsController(AppDbContext db) => _db = db;

    /// <summary>Search the audit log (newest first).</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogResponse>>> GetAll(
        [FromQuery] string? entity,
        [FromQuery] string? entityId,
        [FromQuery] string? username,
        [FromQuery] string? action,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(entity)) query = query.Where(a => a.EntityName == entity);
        if (!string.IsNullOrWhiteSpace(entityId)) query = query.Where(a => a.EntityId == entityId);
        if (!string.IsNullOrWhiteSpace(username)) query = query.Where(a => a.Username == username);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(a => a.Action == action);
        if (from.HasValue) query = query.Where(a => a.Timestamp >= from.Value.Date);
        if (to.HasValue)
        {
            var end = to.Value.Date.AddDays(1);
            query = query.Where(a => a.Timestamp < end);
        }

        return await query
            .OrderByDescending(a => a.Id)
            .Select(a => new AuditLogResponse
            {
                Id = a.Id,
                Timestamp = a.Timestamp,
                UserId = a.UserId,
                Username = a.Username,
                Action = a.Action,
                EntityName = a.EntityName,
                EntityId = a.EntityId,
                OldValues = a.OldValues,
                NewValues = a.NewValues,
                Details = a.Details,
                IpAddress = a.IpAddress
            })
            .ToPagedAsync(page, pageSize);
    }

    /// <summary>Get one audit entry.</summary>
    [HttpGet("{id:long}")]
    public async Task<ActionResult<AuditLogResponse>> GetById(long id)
    {
        var item = await _db.AuditLogs
            .AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new AuditLogResponse
            {
                Id = a.Id,
                Timestamp = a.Timestamp,
                UserId = a.UserId,
                Username = a.Username,
                Action = a.Action,
                EntityName = a.EntityName,
                EntityId = a.EntityId,
                OldValues = a.OldValues,
                NewValues = a.NewValues,
                Details = a.Details,
                IpAddress = a.IpAddress
            })
            .FirstOrDefaultAsync();

        if (item == null) return NotFound();
        return item;
    }
}
