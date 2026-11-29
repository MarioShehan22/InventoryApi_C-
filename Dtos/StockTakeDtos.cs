using System.ComponentModel.DataAnnotations;
using InventoryApi.Models;

namespace InventoryApi.Dtos;

public class StockTakeCreateRequest
{
    [StringLength(500)]
    public string? Note { get; set; }

    /// <summary>Limit the count to one category (optional).</summary>
    public int? CategoryId { get; set; }

    /// <summary>Limit the count to specific products (optional). Leave empty to count everything.</summary>
    public List<int>? ProductIds { get; set; }
}

public class CountEntry
{
    [Range(1, int.MaxValue)]
    public int LineId { get; set; }

    [Range(0, 10000000)]
    public int CountedQuantity { get; set; }
}

public class StockTakeCountsRequest
{
    [Required, MinLength(1)]
    public List<CountEntry> Counts { get; set; } = new();
}

public class StockTakeSummary
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public StockTakeStatus Status { get; set; }
    public string? Note { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int LineCount { get; set; }
    public int CountedCount { get; set; }
}

public class StockTakeLineResponse
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int? BatchId { get; set; }
    public string? BatchNumber { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public int SystemQuantity { get; set; }
    public int? CountedQuantity { get; set; }
    public int? Variance { get; set; }
}

public class StockTakeResponse : StockTakeSummary
{
    public int TotalVariance { get; set; }
    public List<StockTakeLineResponse> Lines { get; set; } = new();
}
