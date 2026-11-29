# Inventory Management REST API (C# / ASP.NET Core 8 / MySQL)

Backend only (no frontend). JWT login with Admin/Staff roles, Swagger UI, no Docker.

## What is included
- **Purchase orders**: draft, send, receive goods (partial receipts), cancel, auto-draft from low stock
- **Sales orders and invoices**: customers, draft, confirm (deducts stock) and invoice, payments, PDF invoice, cancel with stock return
- **Reports and export**: stock valuation, low stock, reorder suggestions, expiring batches, stock movements, sales, top selling, profit, purchases. Output as JSON, Excel, PDF or CSV
- **Barcode and QR codes**: barcode field, scanner lookup, Code128 / QR labels (SVG), barcode generator
- **Batch and expiry tracking**: per-product option, first-expiry-first-out selling, expired stock is never sold
- **Stock-take mode**: snapshot, enter counts, complete to auto-adjust, variance report
- **Low-stock and expiry alerts**: background checker, alert list, email and Telegram notifications
- **Hardened login**: refresh tokens with rotation and reuse detection, account lockout, rate limiting
- **Audit log**: automatic record of who created / changed / deleted what, plus login events

## Requirements
1. [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
2. MySQL Server 8.x installed locally

## Run
1. Start MySQL.
2. Edit `appsettings.json`:
   - `ConnectionStrings:DefaultConnection`: your MySQL password
   - `Jwt:Key`: your own long random secret (32+ characters)
   - `Company`: name / address for invoices
3. In this folder:

       dotnet restore
       dotnet run

4. Open the URL printed in the console. `/` redirects to **Swagger UI**.

The database **`inventory_system_db`** and all tables are created automatically, with sample data and default users.
This version uses a NEW database name because the table structure changed a lot. Your old `inventory_api_db` is left untouched.
(Tables are created by EF Core `EnsureCreated`. If you change the model later, drop the database and let it recreate, or move to EF migrations.)

## Default accounts (change them after the first login!)

| Username | Password | Role |
|----------|----------|------|
| admin | Admin@123 | Admin |
| staff | Staff@123 | Staff |

## Logging in
1. `POST /api/auth/login` with `{ "username": "admin", "password": "Admin@123" }`
2. Use `token` as `Authorization: Bearer <token>` (in Swagger click **Authorize**). It expires after `Jwt:ExpiryMinutes` (30).
3. When it expires call `POST /api/auth/refresh` with `{ "refreshToken": "..." }`. You get a new token AND a new refresh token; the old refresh token stops working. Refresh tokens last `Jwt:RefreshTokenDays` (7).
4. `POST /api/auth/logout` revokes one refresh token, `POST /api/auth/logout-all` revokes all of your sessions.

**Security rules**
- 5 wrong passwords (`Security:MaxFailedAttempts`) lock the account for 15 minutes (`Security:LockoutMinutes`). Response: **423**. An Admin can unlock with `POST /api/users/{id}/unlock`.
- Login and refresh are limited to 10 requests per minute per IP (`Security:AuthRateLimitPerMinute`), everything else 300 per minute. Response: **429** with `Retry-After`.
- Re-using an already-used refresh token revokes every session of that user (stolen-token protection).
- Changing or resetting a password, changing a role or deactivating a user revokes their refresh tokens. A deactivated, locked or role-changed user is rejected immediately even if the access token has not expired.
- Refresh tokens are stored only as SHA-256 hashes. Passwords are BCrypt hashes.

## Who can do what

| Area | Admin | Staff |
|------|:-----:|:-----:|
| View products, categories, suppliers, customers, stock, orders, invoices, alerts, reports | yes | yes |
| Record stock movements | yes | yes |
| Create / edit / delete products, categories, suppliers, delete customers | yes | no |
| Create / edit customers | yes | yes |
| Purchase orders: create, edit, send, cancel, auto-create from low stock | yes | no |
| Purchase orders: receive goods | yes | yes |
| Sales orders: create, edit, confirm, cancel a Draft | yes | yes |
| Sales orders: cancel a Confirmed order (returns stock) | yes | no |
| Invoices: view, PDF, record payments | yes | yes |
| Stock take: start, enter counts | yes | yes |
| Stock take: complete, cancel | yes | no |
| Alerts: view, acknowledge | yes | yes |
| Alerts: run check now | yes | no |
| Reports (all except profit) | yes | yes |
| Profit report | yes | no |
| Users, audit log | yes | no |

401 = not logged in, 403 = not allowed.

## How the main features work

### Batches and expiry
- Set `trackBatches: true` on a product (only possible while its stock is 0).
- **Stock in** needs `batchNumber` (+ `expiryDate` for a new batch). The same batch number adds to the existing batch.
- **Stock out** (manual, or by confirming a sales order) takes from the batches that expire first. Expired batches are never sold; if only expired stock is left you get **409**. Write expired stock off with an `Adjustment` on that batch.
- `GET /api/products/{id}/batches` lists batches. `GET /api/reports/expiring` lists expiring / expired batches.
- For batch products an `Adjustment` needs `batchNumber` and sets that batch's new total.

### Purchase orders
`Draft` -> `Ordered` -> `PartiallyReceived` -> `Received` (or `Cancelled` before anything is received).
Receiving (`POST /api/purchaseorders/{id}/receive`) adds stock, creates batches when needed and updates the product cost price to the order's unit cost.
`POST /api/purchaseorders/from-low-stock` creates one Draft per supplier for low-stock products (suggested qty = 2 x reorder level - stock), skipping products already on an open order.

### Sales orders and invoices
`Draft` (no stock effect) -> `POST /api/salesorders/{id}/confirm` -> stock is deducted and an invoice is created (`Unpaid`).
Payments (`POST /api/invoices/{id}/payments`) move it to `PartiallyPaid` / `Paid`. Download `GET /api/invoices/{id}/pdf`.
Totals: subtotal - discount + tax (tax rate applies to the discounted subtotal, rounded to 2 decimals).
Cancelling a confirmed order is Admin-only, blocked once payments exist, and puts the stock back into the same batches.

### Stock take
1. `POST /api/stocktakes` (optionally `categoryId` / `productIds`). Lines hold the expected quantity (per batch for batch products).
2. `PUT /api/stocktakes/{id}/counts` as often as you like.
3. `POST /api/stocktakes/{id}/complete` (Admin): each counted line that differs becomes an `Adjustment` (reference `StockTake`). Uncounted lines are untouched.
Pause stock movements while counting: the counted quantity replaces the system quantity.

### Alerts
A background job runs every `Alerts:CheckIntervalMinutes` (60) and opens alerts for low stock, batches expiring within `Alerts:ExpiryWarningDays` (30) and expired batches with stock. Alerts resolve themselves when fixed.
To receive them set `Notifications:Email` (SMTP; for Gmail use an app password) and/or `Notifications:Telegram` (bot token + chat id) and set `Enabled` to true. Each new alert is sent once.
`POST /api/alerts/check-now` runs the check immediately.

### Barcodes and QR
`GET /api/products/barcode/{code}` finds a product by scanned barcode (or SKU).
`GET /api/products/{id}/label?type=barcode|qr` returns an SVG (Code128 of the barcode, or the SKU when no barcode is set).
`POST /api/products/{id}/barcode/generate` assigns `INV` + 8 digits.

### Reports
`GET /api/reports/{name}?format=json|xlsx|pdf|csv` (dates: `from=yyyy-MM-dd&to=yyyy-MM-dd`, default last 30 days):
`stock-valuation`, `low-stock`, `reorder-suggestions`, `expiring?days=30`, `stock-movements`, `sales`, `top-selling?top=10`, `profit` (Admin), `purchases`.

### Audit log
Every create / update / delete of business data is recorded automatically (old and new values as JSON, user, IP, time). Passwords are masked. Login, failed login, lockout, unlock, logout, password change/reset and token-reuse events are logged too.
`GET /api/audit-logs?entity=Product&entityId=5&username=admin&action=Update&from=...&to=...` (Admin).

## Endpoint overview
`/api/auth/*`, `/api/users/*`, `/api/dashboard`, `/api/categories`, `/api/suppliers`, `/api/customers`, `/api/products` (+ `barcode/{code}`, `{id}/label`, `{id}/batches`, `{id}/transactions`, `{id}/barcode/generate`),
`/api/stock`, `/api/purchaseorders` (+ `{id}/order|receive|cancel`, `from-low-stock`), `/api/salesorders` (+ `{id}/confirm|cancel`),
`/api/invoices` (+ `{id}/pdf`, `{id}/payments`), `/api/stocktakes` (+ `{id}/counts|complete|cancel`), `/api/alerts` (+ `summary`, `{id}/acknowledge`, `check-now`),
`/api/reports/*`, `/api/audit-logs`. `InventoryApi.http` has an example for each.

Errors use RFC 7807 ProblemDetails. 400 validation, 404 not found, 409 business rule (not enough stock, duplicate, wrong status ...), 423 locked, 429 rate limited.
Dates and times are UTC.

## Before production
- Move `Jwt:Key`, the database password and SMTP / Telegram secrets out of `appsettings.json` (environment variables such as `Jwt__Key`, or user-secrets).
- Change the default passwords. Restrict CORS in `Program.cs` (currently open) and use HTTPS.
- Behind a reverse proxy, add forwarded-headers handling so rate limiting and the audit log see the real client IP.
- MariaDB instead of MySQL? In `Program.cs` use `MariaDbServerVersion(new Version(10, 11, 0))`.
- PDF export uses QuestPDF under its free Community license (check its terms for your company size).

## Structure
    Controllers/  Auth, Users, Products, Categories, Suppliers, Customers, Stock, PurchaseOrders, SalesOrders,
                  Invoices, StockTakes, Alerts, Reports, AuditLogs, Dashboard
    Dtos/         Request / response models (validation lives here)
    Models/       EF Core entities
    Services/     StockService (all stock changes, row-locked), TokenService, AlertService + background job,
                  NotificationService, report / invoice PDF + Excel export, barcode SVG
    Data/         AppDbContext (automatic audit log), SeedData
    Extensions/   paging and claims helpers
