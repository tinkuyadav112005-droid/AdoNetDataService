using System.Data;
using AdoNetDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoNetDataService.Data;

public class ProductRepository : IProductRepository
{
    private readonly string _connectionString;

    public ProductRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
    }

    // ---------------------------------------------------------------
    // CONNECTED MODEL: CRUD with SqlConnection / SqlCommand / SqlDataReader
    // ---------------------------------------------------------------

    public async Task<Product?> GetByIdAsync(int id)
    {
        const string sql = @"SELECT ProductId, Name, Category, Price, Stock, CreatedAt
                             FROM dbo.Products WHERE ProductId = @Id";

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapProduct(reader) : null;
    }

    public async Task<int> CreateAsync(Product product)
    {
        const string sql = @"INSERT INTO dbo.Products (Name, Category, Price, Stock)
                             OUTPUT INSERTED.ProductId
                             VALUES (@Name, @Category, @Price, @Stock)";

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        AddProductParameters(cmd, product);

        await conn.OpenAsync();
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    public async Task<bool> UpdateAsync(Product product)
    {
        const string sql = @"UPDATE dbo.Products
                             SET Name = @Name, Category = @Category, Price = @Price, Stock = @Stock
                             WHERE ProductId = @Id";

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        AddProductParameters(cmd, product);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = product.ProductId;

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        const string sql = "DELETE FROM dbo.Products WHERE ProductId = @Id";

        await using var conn = new SqlConnection(_connectionString);
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@Id", SqlDbType.Int).Value = id;

        await conn.OpenAsync();
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    // ---------------------------------------------------------------
    // DISCONNECTED MODEL: SqlDataAdapter + DataSet (read-heavy endpoint)
    // Returns two tables: Products (filtered) and CategoryStats (aggregates).
    // The adapter opens/closes the connection itself.
    // ---------------------------------------------------------------

    public DataSet GetCatalogSummary(string? category)
    {
        const string productsSql = @"SELECT ProductId, Name, Category, Price, Stock
                                     FROM dbo.Products
                                     WHERE (@Category IS NULL OR Category = @Category)
                                     ORDER BY Name";

        const string statsSql = @"SELECT Category,
                                         COUNT(*)          AS ProductCount,
                                         SUM(Stock)        AS TotalStock,
                                         AVG(Price)        AS AveragePrice
                                  FROM dbo.Products
                                  WHERE (@Category IS NULL OR Category = @Category)
                                  GROUP BY Category";

        var ds = new DataSet("Catalog");

        using var conn = new SqlConnection(_connectionString);
        FillTable(conn, productsSql, category, ds, "Products");
        FillTable(conn, statsSql, category, ds, "CategoryStats");
        return ds;
    }

    private static void FillTable(SqlConnection conn, string sql, string? category, DataSet ds, string tableName)
    {
        using var adapter = new SqlDataAdapter(sql, conn);
        adapter.SelectCommand.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value =
            (object?)category ?? DBNull.Value;
        adapter.Fill(ds, tableName);
    }

    // ---------------------------------------------------------------
    // TRANSACTION: create an order across three tables atomically.
    //   1. Decrement stock (fails if insufficient)
    //   2. Insert Orders row
    //   3. Insert OrderItems rows
    // Any failure rolls everything back.
    // ---------------------------------------------------------------

    public async Task<OrderResult> CreateOrderAsync(CreateOrderRequest request)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        try
        {
            decimal total = 0;
            var lines = new List<(int ProductId, int Qty, decimal Price)>();

            foreach (var item in request.Items)
            {
                // Atomic check-and-decrement: only updates if enough stock exists.
                const string stockSql = @"UPDATE dbo.Products
                                          SET Stock = Stock - @Qty
                                          OUTPUT INSERTED.Price
                                          WHERE ProductId = @ProductId AND Stock >= @Qty";

                await using var stockCmd = new SqlCommand(stockSql, conn, tx);
                stockCmd.Parameters.Add("@Qty", SqlDbType.Int).Value = item.Quantity;
                stockCmd.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;

                var priceObj = await stockCmd.ExecuteScalarAsync();
                if (priceObj is null)
                    throw new InvalidOperationException(
                        $"Product {item.ProductId} not found or insufficient stock.");

                var price = (decimal)priceObj;
                total += price * item.Quantity;
                lines.Add((item.ProductId, item.Quantity, price));
            }

            const string orderSql = @"INSERT INTO dbo.Orders (CustomerName, TotalAmount)
                                      OUTPUT INSERTED.OrderId
                                      VALUES (@Customer, @Total)";

            int orderId;
            await using (var orderCmd = new SqlCommand(orderSql, conn, tx))
            {
                orderCmd.Parameters.Add("@Customer", SqlDbType.NVarChar, 100).Value = request.CustomerName;
                var totalParam = orderCmd.Parameters.Add("@Total", SqlDbType.Decimal);
                totalParam.Precision = 12; totalParam.Scale = 2; totalParam.Value = total;
                orderId = (int)(await orderCmd.ExecuteScalarAsync())!;
            }

            const string itemSql = @"INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
                                     VALUES (@OrderId, @ProductId, @Qty, @Price)";

            foreach (var (productId, qty, price) in lines)
            {
                await using var itemCmd = new SqlCommand(itemSql, conn, tx);
                itemCmd.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                itemCmd.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;
                itemCmd.Parameters.Add("@Qty", SqlDbType.Int).Value = qty;
                var p = itemCmd.Parameters.Add("@Price", SqlDbType.Decimal);
                p.Precision = 10; p.Scale = 2; p.Value = price;
                await itemCmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return new OrderResult { OrderId = orderId, TotalAmount = total };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // ---------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------

    private static Product MapProduct(SqlDataReader r) => new()
    {
        ProductId = r.GetInt32(r.GetOrdinal("ProductId")),
        Name      = r.GetString(r.GetOrdinal("Name")),
        Category  = r.GetString(r.GetOrdinal("Category")),
        Price     = r.GetDecimal(r.GetOrdinal("Price")),
        Stock     = r.GetInt32(r.GetOrdinal("Stock")),
        CreatedAt = r.GetDateTime(r.GetOrdinal("CreatedAt"))
    };

    private static void AddProductParameters(SqlCommand cmd, Product p)
    {
        cmd.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = p.Name;
        cmd.Parameters.Add("@Category", SqlDbType.NVarChar, 50).Value = p.Category;
        var price = cmd.Parameters.Add("@Price", SqlDbType.Decimal);
        price.Precision = 10; price.Scale = 2; price.Value = p.Price;
        cmd.Parameters.Add("@Stock", SqlDbType.Int).Value = p.Stock;
    }
}
