using InventoryApi.Data;
using InventoryApi.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryApi.Services;

public class StockMovementResult
{
    public Product Product { get; init; } = null!;
    public List<StockTransaction> Transactions { get; } = new();
    public int NewQuantity => Product.QuantityInStock;
}

/// <summary>
/// Single place where stock quantities change. Every method must be called inside a database transaction.
/// The product row (and its batches) are locked with SELECT ... FOR UPDATE, so concurrent requests
/// can never oversell. Callers must call SaveChangesAsync and commit the transaction afterwards.
/// </summary>
public class StockService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _user;

    public StockService(AppDbContext db, ICurrentUser user)
    {
        _db = db;
        _user = user;
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public async Task<StockMovementResult> StockInAsync(int productId, int quantity, string? note,
        string? batchNumber, DateOnly? expiryDate, string? refType, int? refId)
    {
        var product = await LockProductAsync(productId);

        if (quantity < 1) throw new BusinessException("Quantity must be at least 1.", 400);

        ProductBatch? batch = null;
        if (product.TrackBatches)
        {
            if (string.IsNullOrWhiteSpace(batchNumber))
                throw new BusinessException("Batch number is required for batch-tracked products.", 400,
                    $"Product {product.Sku} tracks batches.");
            if (expiryDate.HasValue && expiryDate.Value < Today)
                throw new BusinessException("Expiry date is in the past.", 400);

            var number = batchNumber.Trim();
            var batches = await LoadBatchesAsync(productId);
            batch = batches.FirstOrDefault(b => string.Equals(b.BatchNumber, number, StringComparison.OrdinalIgnoreCase));

            if (batch == null)
            {
                batch = new ProductBatch
                {
                    ProductId = productId,
                    BatchNumber = number,
                    ExpiryDate = expiryDate,
                    Quantity = 0,
                    ReceivedAt = DateTime.UtcNow
                };
                _db.ProductBatches.Add(batch);
            }
            else if (expiryDate.HasValue && batch.ExpiryDate.HasValue && batch.ExpiryDate != expiryDate)
            {
                throw new BusinessException("This batch already exists with a different expiry date.", 409);
            }
            else if (expiryDate.HasValue && !batch.ExpiryDate.HasValue)
            {
                batch.ExpiryDate = expiryDate;
            }

            batch.Quantity += quantity;
        }

        product.QuantityInStock += quantity;

        var result = new StockMovementResult { Product = product };
        result.Transactions.Add(AddTransaction(product, batch, StockTransactionType.StockIn, quantity, note, refType, refId));
        return result;
    }

    public async Task<StockMovementResult> StockOutAsync(int productId, int quantity, string? note,
        string? refType, int? refId)
    {
        var product = await LockProductAsync(productId);

        if (quantity < 1) throw new BusinessException("Quantity must be at least 1.", 400);

        if (product.QuantityInStock < quantity)
            throw new BusinessException("Not enough stock.", 409,
                $"{product.Sku}: requested {quantity}, but only {product.QuantityInStock} available.");

        var result = new StockMovementResult { Product = product };

        if (!product.TrackBatches)
        {
            product.QuantityInStock -= quantity;
            result.Transactions.Add(AddTransaction(product, null, StockTransactionType.StockOut, quantity, note, refType, refId));
            return result;
        }

        // First-expiry-first-out. Expired batches are never sold.
        var today = Today;
        var batches = (await LoadBatchesAsync(productId))
            .Where(b => b.Quantity > 0 && (b.ExpiryDate == null || b.ExpiryDate.Value >= today))
            .OrderBy(b => b.ExpiryDate == null)
            .ThenBy(b => b.ExpiryDate)
            .ThenBy(b => b.ReceivedAt)
            .ToList();

        var sellable = batches.Sum(b => b.Quantity);
        if (sellable < quantity)
            throw new BusinessException("Not enough sellable (non-expired) stock.", 409,
                $"{product.Sku}: requested {quantity}, sellable {sellable}, total in stock {product.QuantityInStock} (expired batches cannot be sold).");

        var remaining = quantity;
        foreach (var batch in batches)
        {
            if (remaining == 0) break;
            var take = Math.Min(batch.Quantity, remaining);
            batch.Quantity -= take;
            remaining -= take;
            result.Transactions.Add(AddTransaction(product, batch, StockTransactionType.StockOut, take, note, refType, refId));
        }

        product.QuantityInStock -= quantity;
        return result;
    }

    /// <summary>
    /// Sets the quantity to a counted value. For batch-tracked products a batch (id or number) is required
    /// and the batch quantity is set. The transaction Quantity holds the new total.
    /// </summary>
    public async Task<StockMovementResult> AdjustAsync(int productId, int newQuantity, string? note,
        string? batchNumber, int? batchId, string? refType, int? refId)
    {
        var product = await LockProductAsync(productId);

        if (newQuantity < 0) throw new BusinessException("Quantity cannot be negative.", 400);

        var result = new StockMovementResult { Product = product };

        if (!product.TrackBatches)
        {
            product.QuantityInStock = newQuantity;
            result.Transactions.Add(AddTransaction(product, null, StockTransactionType.Adjustment, newQuantity, note, refType, refId));
            return result;
        }

        if (batchId == null && string.IsNullOrWhiteSpace(batchNumber))
            throw new BusinessException("A batch number is required to adjust a batch-tracked product.", 400);

        var batches = await LoadBatchesAsync(productId);
        var batch = batchId.HasValue
            ? batches.FirstOrDefault(b => b.Id == batchId.Value)
            : batches.FirstOrDefault(b => string.Equals(b.BatchNumber, batchNumber!.Trim(), StringComparison.OrdinalIgnoreCase));

        if (batch == null) throw new BusinessException("Batch not found.", 404);

        product.QuantityInStock += newQuantity - batch.Quantity;
        batch.Quantity = newQuantity;

        result.Transactions.Add(AddTransaction(product, batch, StockTransactionType.Adjustment, newQuantity, note, refType, refId));
        return result;
    }

    /// <summary>Puts back everything a document (e.g. a sales order) took out, into the same batches.</summary>
    public async Task ReverseStockOutAsync(string refType, int refId, string note)
    {
        var outs = await _db.StockTransactions
            .Where(t => t.ReferenceType == refType && t.ReferenceId == refId && t.Type == StockTransactionType.StockOut)
            .ToListAsync();

        foreach (var original in outs)
        {
            var product = await LockProductAsync(original.ProductId);
            ProductBatch? batch = null;

            if (original.BatchId.HasValue)
            {
                var batches = await LoadBatchesAsync(product.Id);
                batch = batches.FirstOrDefault(b => b.Id == original.BatchId.Value);
                if (batch != null) batch.Quantity += original.Quantity;
            }

            product.QuantityInStock += original.Quantity;
            AddTransaction(product, batch, StockTransactionType.StockIn, original.Quantity, note, refType, refId);
        }
    }

    // ---------------- helpers ----------------

    public async Task<Product> LockProductAsync(int productId)
    {
        if (_db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Stock operations must run inside a database transaction.");

        var rows = await _db.Products
            .FromSqlInterpolated($"SELECT * FROM Products WHERE Id = {productId} FOR UPDATE")
            .ToListAsync();

        return rows.FirstOrDefault() ?? throw new BusinessException("Product not found.", 404);
    }

    private async Task<List<ProductBatch>> LoadBatchesAsync(int productId)
    {
        var rows = await _db.ProductBatches
            .FromSqlInterpolated($"SELECT * FROM ProductBatches WHERE ProductId = {productId} FOR UPDATE")
            .ToListAsync();

        // include batches created earlier in this same request that are not saved yet
        foreach (var local in _db.ProductBatches.Local.Where(b => b.ProductId == productId))
            if (!rows.Contains(local)) rows.Add(local);

        return rows;
    }

    private StockTransaction AddTransaction(Product product, ProductBatch? batch, StockTransactionType type,
        int quantity, string? note, string? refType, int? refId)
    {
        var transaction = new StockTransaction
        {
            ProductId = product.Id,
            Batch = batch,
            Type = type,
            Quantity = quantity,
            Note = note,
            ReferenceType = refType ?? "Manual",
            ReferenceId = refId,
            PerformedBy = _user.Username,
            CreatedAt = DateTime.UtcNow
        };
        _db.StockTransactions.Add(transaction);
        return transaction;
    }
}
