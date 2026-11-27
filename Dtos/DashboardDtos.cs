namespace InventoryApi.Dtos;

public class DashboardResponse
{
    public int TotalProducts { get; set; }
    public int TotalCategories { get; set; }
    public int TotalSuppliers { get; set; }
    public decimal TotalStockValue { get; set; }
    public int LowStockCount { get; set; }
    public List<ProductResponse> LowStockProducts { get; set; } = new();
    public List<StockTransactionResponse> RecentTransactions { get; set; } = new();
}
