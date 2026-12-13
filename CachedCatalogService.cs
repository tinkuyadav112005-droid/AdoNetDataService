using System.Data;
using AdoNetDataService.Data;
using AdoNetDataService.Models;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AdoNetDataService.Services;

/// <summary>
/// Wraps the repository with IMemoryCache. Expiration is configurable via
/// the "Cache:ExpirationSeconds" setting in appsettings.json.
/// Write operations invalidate the affected cache entries so clients never read stale data.
/// </summary>
public class CachedCatalogService
{
    private const string ProductKeyPrefix = "product:";
    private const string CatalogKeyPrefix = "catalog:";

    private readonly IProductRepository _repo;
    private readonly IMemoryCache _cache;
    private readonly MemoryCacheEntryOptions _options;

    // Tracks catalog keys so they can all be evicted after a write.
    private CancellationTokenSource _catalogResetToken = new();

    public CachedCatalogService(
        IProductRepository repo,
        IMemoryCache cache,
        IOptions<CacheSettings> settings)
    {
        _repo = repo;
        _cache = cache;
        _options = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(TimeSpan.FromSeconds(settings.Value.ExpirationSeconds));
    }

    public async Task<Product?> GetProductAsync(int id)
    {
        var key = ProductKeyPrefix + id;
        if (_cache.TryGetValue(key, out Product? cached))
            return cached;

        var product = await _repo.GetByIdAsync(id);
        if (product is not null)
            _cache.Set(key, product, _options);
        return product;
    }

    /// <summary>Disconnected read: DataSet is shaped into plain objects for JSON.</summary>
    public object GetCatalog(string? category)
    {
        var key = CatalogKeyPrefix + (category ?? "all").ToLowerInvariant();
        if (_cache.TryGetValue(key, out object? cached) && cached is not null)
            return cached;

        var ds = _repo.GetCatalogSummary(category);

        var products = ds.Tables["Products"]!.AsEnumerable().Select(r => new
        {
            productId = r.Field<int>("ProductId"),
            name      = r.Field<string>("Name"),
            category  = r.Field<string>("Category"),
            price     = r.Field<decimal>("Price"),
            stock     = r.Field<int>("Stock")
        }).ToList();

        var stats = ds.Tables["CategoryStats"]!.AsEnumerable().Select(r => new
        {
            category     = r.Field<string>("Category"),
            productCount = r.Field<int>("ProductCount"),
            totalStock   = r.Field<int?>("TotalStock") ?? 0,
            averagePrice = Math.Round(r.Field<decimal>("AveragePrice"), 2)
        }).ToList();

        var result = new { products, categoryStats = stats };

        var entryOptions = new MemoryCacheEntryOptions()
            .SetAbsoluteExpiration(_options.AbsoluteExpirationRelativeToNow!.Value)
            .AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(_catalogResetToken.Token));

        _cache.Set(key, result, entryOptions);
        return result;
    }

    public async Task<int> CreateProductAsync(Product p)
    {
        var id = await _repo.CreateAsync(p);
        InvalidateCatalog();
        return id;
    }

    public async Task<bool> UpdateProductAsync(Product p)
    {
        var ok = await _repo.UpdateAsync(p);
        if (ok) { _cache.Remove(ProductKeyPrefix + p.ProductId); InvalidateCatalog(); }
        return ok;
    }

    public async Task<bool> DeleteProductAsync(int id)
    {
        var ok = await _repo.DeleteAsync(id);
        if (ok) { _cache.Remove(ProductKeyPrefix + id); InvalidateCatalog(); }
        return ok;
    }

    public async Task<OrderResult> CreateOrderAsync(CreateOrderRequest request)
    {
        var result = await _repo.CreateOrderAsync(request);

        // Stock changed for every product in the order, so evict them all.
        foreach (var item in request.Items)
            _cache.Remove(ProductKeyPrefix + item.ProductId);
        InvalidateCatalog();

        return result;
    }

    private void InvalidateCatalog()
    {
        var old = Interlocked.Exchange(ref _catalogResetToken, new CancellationTokenSource());
        old.Cancel();
        old.Dispose();
    }
}
