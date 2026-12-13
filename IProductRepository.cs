using System.Data;
using AdoNetDataService.Models;

namespace AdoNetDataService.Data;

public interface IProductRepository
{
    // Connected model (SqlConnection + SqlCommand + SqlDataReader)
    Task<Product?> GetByIdAsync(int id);
    Task<int> CreateAsync(Product product);
    Task<bool> UpdateAsync(Product product);
    Task<bool> DeleteAsync(int id);

    // Disconnected model (SqlDataAdapter + DataSet) for read-heavy endpoints
    DataSet GetCatalogSummary(string? category);

    // Multi-table transaction (Orders + OrderItems + Products stock)
    Task<OrderResult> CreateOrderAsync(CreateOrderRequest request);
}
