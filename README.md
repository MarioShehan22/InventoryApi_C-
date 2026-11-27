# Inventory Management REST API (C# / ASP.NET Core 8 / MySQL)

JSON REST API with Swagger UI. No Docker needed.

## Requirements
1. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
2. MySQL Server 8.x installed locally

## Run
1. Start MySQL.
2. Edit `appsettings.json` and set your MySQL password:

       "DefaultConnection": "Server=localhost;Port=3306;Database=inventory_api_db;User=root;Password=YOUR_MYSQL_PASSWORD;"

3. In this folder:

       dotnet restore
       dotnet run

4. Open the URL printed in the console. `/` redirects to **Swagger UI** (`/swagger`) where you can try every endpoint.

The database and tables are created automatically and filled with sample data on first run.
`InventoryApi.http` has ready-made requests; `Database/schema.sql` is an optional manual schema.

## Endpoints

| Method | URL | Description |
|--------|-----|-------------|
| GET | /api/dashboard | Totals, low-stock products, recent movements |
| GET | /api/categories | List categories |
| GET | /api/categories/{id} | Get one |
| POST | /api/categories | Create |
| PUT | /api/categories/{id} | Update |
| DELETE | /api/categories/{id} | Delete (409 if it still has products) |
| GET/POST | /api/suppliers | List / create |
| GET/PUT/DELETE | /api/suppliers/{id} | Get / update / delete |
| GET | /api/products?search=&categoryId=&supplierId=&lowStock=&page=&pageSize= | Paged list with filters |
| GET | /api/products/{id} | Get one |
| GET | /api/products/{id}/transactions | Stock history of a product |
| POST | /api/products | Create (optional `quantityInStock` = opening stock) |
| PUT | /api/products/{id} | Update details (stock is changed only via /api/stock) |
| DELETE | /api/products/{id} | Delete product + its history |
| GET | /api/stock?productId=&type=&page=&pageSize= | Paged stock movements |
| POST | /api/stock | Record `StockIn`, `StockOut` or `Adjustment` |

### Stock movement body

    POST /api/stock
    { "productId": 1, "type": "StockOut", "quantity": 5, "note": "Sale #881" }

- `StockIn` adds, `StockOut` removes, `Adjustment` sets the new total quantity.
- `StockOut` returns **409** when there is not enough stock; stock never goes negative.
- Updates are atomic, so concurrent requests cannot oversell.

### Status codes
200 OK · 201 Created · 204 No Content · 400 validation error · 404 not found · 409 conflict (duplicate SKU/name, insufficient stock, category in use).
Errors use the standard RFC 7807 `ProblemDetails` JSON format.

### curl example

    curl -X POST http://localhost:5000/api/products \
      -H "Content-Type: application/json" \
      -d '{"sku":"FUR-001","name":"Office Chair","categoryId":1,"unitPrice":18500,"reorderLevel":3,"quantityInStock":10}'

## Notes
- Timestamps are stored and returned in UTC.
- CORS is open (`AllowAll`) so any frontend (React, etc.) can call it. Restrict it in `Program.cs` before going to production.
- The API has no authentication yet. Add JWT before exposing it publicly.
- MariaDB instead of MySQL? In `Program.cs` change `MySqlServerVersion(new Version(8, 0, 36))` to `MariaDbServerVersion(new Version(10, 11, 0))`.

## Structure
    Controllers/  Categories, Suppliers, Products, Stock, Dashboard
    Dtos/         Request / response models (validation lives here)
    Models/       EF Core entities
    Data/         AppDbContext, SeedData
    Database/     schema.sql (optional)
