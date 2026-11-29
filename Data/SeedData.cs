using InventoryApi.Models;

namespace InventoryApi.Data;

public static class SeedData
{
    /// <summary>Creates the default Admin and Staff accounts when the Users table is empty.</summary>
    public static void EnsureUsers(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (db.Users.Any()) return;

        var adminPassword = config["SeedUsers:AdminPassword"] ?? "Admin@123";
        var staffPassword = config["SeedUsers:StaffPassword"] ?? "Staff@123";

        db.Users.AddRange(
            new AppUser
            {
                Username = "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                FullName = "System Administrator",
                Role = Roles.Admin
            },
            new AppUser
            {
                Username = "staff",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(staffPassword),
                FullName = "Store Staff",
                Role = Roles.Staff
            });
        db.SaveChanges();

        logger.LogWarning("Default users 'admin' and 'staff' were created. Change their passwords after the first login!");
    }

    /// <summary>Sample categories, supplier, customer and products (only on an empty database).</summary>
    public static void Initialize(AppDbContext db)
    {
        if (db.Categories.Any()) return;

        var electronics = new Category { Name = "Electronics", Description = "Devices and accessories" };
        var office = new Category { Name = "Office Supplies", Description = "Stationery and office items" };
        var grocery = new Category { Name = "Grocery", Description = "Food and beverages" };
        db.Categories.AddRange(electronics, office, grocery);

        var supplier = new Supplier
        {
            Name = "ABC Traders",
            ContactName = "Nimal Perera",
            Email = "sales@abctraders.example",
            Phone = "0771234567",
            Address = "Colombo, Sri Lanka"
        };
        db.Suppliers.Add(supplier);
        db.Customers.Add(new Customer { Name = "Walk-in Customer" });
        db.SaveChanges();

        var products = new[]
        {
            new Product { Sku = "ELEC-001", Barcode = "4790000000011", Name = "USB-C Cable 1m",        CategoryId = electronics.Id, SupplierId = supplier.Id, UnitPrice = 850m,  CostPrice = 520m,  QuantityInStock = 40, ReorderLevel = 10 },
            new Product { Sku = "ELEC-002", Barcode = "4790000000028", Name = "Wireless Mouse",        CategoryId = electronics.Id, SupplierId = supplier.Id, UnitPrice = 2500m, CostPrice = 1700m, QuantityInStock = 4,  ReorderLevel = 8 },
            new Product { Sku = "OFF-001",  Barcode = "4790000000035", Name = "A4 Paper (500 sheets)", CategoryId = office.Id,      SupplierId = supplier.Id, UnitPrice = 1450m, CostPrice = 1100m, QuantityInStock = 25, ReorderLevel = 10 },
            new Product { Sku = "GRO-001",  Barcode = "4790000000042", Name = "Fresh Milk 1L",         CategoryId = grocery.Id,     SupplierId = supplier.Id, UnitPrice = 450m,  CostPrice = 340m,  QuantityInStock = 60, ReorderLevel = 15, TrackBatches = true }
        };
        db.Products.AddRange(products);
        db.SaveChanges();

        // two batches of the batch-tracked product (30 + 30), different expiry dates
        var milk = products[3];
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var batchA = new ProductBatch { ProductId = milk.Id, BatchNumber = "MILK-A", ExpiryDate = today.AddDays(10), Quantity = 30 };
        var batchB = new ProductBatch { ProductId = milk.Id, BatchNumber = "MILK-B", ExpiryDate = today.AddDays(25), Quantity = 30 };
        db.ProductBatches.AddRange(batchA, batchB);
        db.SaveChanges();

        foreach (var p in products)
        {
            if (p.TrackBatches)
            {
                db.StockTransactions.Add(new StockTransaction { ProductId = p.Id, BatchId = batchA.Id, Type = StockTransactionType.StockIn, Quantity = 30, Note = "Opening stock", ReferenceType = "Manual", PerformedBy = "system" });
                db.StockTransactions.Add(new StockTransaction { ProductId = p.Id, BatchId = batchB.Id, Type = StockTransactionType.StockIn, Quantity = 30, Note = "Opening stock", ReferenceType = "Manual", PerformedBy = "system" });
            }
            else
            {
                db.StockTransactions.Add(new StockTransaction { ProductId = p.Id, Type = StockTransactionType.StockIn, Quantity = p.QuantityInStock, Note = "Opening stock", ReferenceType = "Manual", PerformedBy = "system" });
            }
        }
        db.SaveChanges();
    }
}
