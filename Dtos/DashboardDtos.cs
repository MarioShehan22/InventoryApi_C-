namespace InventoryApi.Dtos;

public class DashboardResponse
{
    public int TotalProducts { get; set; }
    public int TotalCategories { get; set; }
    public int TotalSuppliers { get; set; }
    public int TotalCustomers { get; set; }
    public decimal TotalStockValue { get; set; }
    public int LowStockCount { get; set; }
    public int OpenAlerts { get; set; }
    public int ExpiringSoonBatches { get; set; }
    public int OpenPurchaseOrders { get; set; }
    public int UnpaidInvoices { get; set; }
    public decimal OutstandingAmount { get; set; }
    public decimal SalesLast30Days { get; set; }
    public List<ProductResponse> LowStockProducts { get; set; } = new();
    public List<StockTransactionResponse> RecentTransactions { get; set; } = new();
}
