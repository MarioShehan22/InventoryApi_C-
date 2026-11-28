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
        db.SaveChanges();

        var products = new[]
        {
            new Product { Sku = "ELEC-001", Name = "USB-C Cable 1m",       CategoryId = electronics.Id, SupplierId = supplier.Id, UnitPrice = 850m,  QuantityInStock = 40, ReorderLevel = 10 },
            new Product { Sku = "ELEC-002", Name = "Wireless Mouse",       CategoryId = electronics.Id, SupplierId = supplier.Id, UnitPrice = 2500m, QuantityInStock = 4,  ReorderLevel = 8 },
            new Product { Sku = "OFF-001",  Name = "A4 Paper (500 sheets)", CategoryId = office.Id,     SupplierId = supplier.Id, UnitPrice = 1450m, QuantityInStock = 25, ReorderLevel = 10 },
            new Product { Sku = "GRO-001",  Name = "Green Tea 100g",       CategoryId = grocery.Id,     SupplierId = supplier.Id, UnitPrice = 650m,  QuantityInStock = 60, ReorderLevel = 15 }
        };
        db.Products.AddRange(products);
        db.SaveChanges();

        foreach (var p in products)
        {
            db.StockTransactions.Add(new StockTransaction
            {
                ProductId = p.Id,
                Type = StockTransactionType.StockIn,
                Quantity = p.QuantityInStock,
                Note = "Opening stock"
            });
        }
        db.SaveChanges();
    }
}
