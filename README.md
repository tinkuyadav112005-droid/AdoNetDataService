# ADO.NET Data Service with Caching and Web API

A reusable data access layer built with **ADO.NET** (connected and disconnected models), exposed through an **ASP.NET Core Web API** with **in-memory caching**.

## Features

| Requirement | Where |
|---|---|
| CRUD with `SqlConnection` / `SqlCommand` and parameterized queries | `Data/ProductRepository.cs` (`GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`) |
| Disconnected retrieval with `SqlDataAdapter` + `DataSet` | `ProductRepository.GetCatalogSummary` |
| Transaction across multiple tables (commit / rollback) | `ProductRepository.CreateOrderAsync` |
| 3+ REST endpoints returning JSON | `Controllers/ProductsController.cs`, `Controllers/OrdersController.cs` |
| Memory cache with configurable expiration | `Services/CachedCatalogService.cs`, `appsettings.json` -> `Cache:ExpirationSeconds` |

## Project structure

```
AdoNetDataService/
├── Controllers/        # REST endpoints
├── Data/               # ADO.NET repository (connected + disconnected + transactions)
├── Models/             # DTOs and settings
├── Services/           # Caching layer
├── Database/schema.sql # Tables + sample data
├── Program.cs
└── appsettings.json
```

## Getting started

**Prerequisites:** .NET 8 SDK, SQL Server (LocalDB, Express or full).

1. Run `Database/schema.sql` in SSMS or Azure Data Studio.
2. Update `ConnectionStrings:DefaultConnection` in `appsettings.json` if needed.
3. Run the API:
   ```bash
   dotnet restore
   dotnet run
   ```
4. Open the Swagger UI at `https://localhost:<port>/swagger`.

## Endpoints

| Method | URL | Description |
|---|---|---|
| GET | `/api/products?category=Accessories` | Catalog + category stats (DataSet, cached) |
| GET | `/api/products/{id}` | Single product (DataReader, cached) |
| POST | `/api/products` | Create product |
| PUT | `/api/products/{id}` | Update product |
| DELETE | `/api/products/{id}` | Delete product |
| POST | `/api/orders` | Place an order (transaction over 3 tables) |

### Example order request

```json
POST /api/orders
{
  "customerName": "Asha",
  "items": [
    { "productId": 1, "quantity": 2 },
    { "productId": 4, "quantity": 1 }
  ]
}
```

If any item has insufficient stock, the whole transaction is rolled back and a `400` is returned.

## Design notes

- **SQL injection:** every query uses typed `SqlParameter`s; no string concatenation of user input.
- **Connections:** short-lived, created per call inside `using` blocks so ADO.NET connection pooling does the heavy lifting.
- **Atomic stock check:** `UPDATE ... WHERE Stock >= @Qty` avoids race conditions between read and write.
- **Cache invalidation:** all writes evict the affected product entries and every catalog entry (via a `CancellationChangeToken`), so clients don't read stale data. Absolute expiration is a fallback.
- **Config:** change `Cache:ExpirationSeconds` without recompiling.
