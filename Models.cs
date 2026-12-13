using System.ComponentModel.DataAnnotations;

namespace AdoNetDataService.Models;

public class Product
{
    public int ProductId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string Category { get; set; } = string.Empty;

    [Range(0, 1_000_000)]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue)]
    public int Stock { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class OrderItemRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, 10_000)]
    public int Quantity { get; set; }
}

public class CreateOrderRequest
{
    [Required, StringLength(100)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MinLength(1)]
    public List<OrderItemRequest> Items { get; set; } = new();
}

public class OrderResult
{
    public int OrderId { get; set; }
    public decimal TotalAmount { get; set; }
}

public class CacheSettings
{
    /// <summary>Absolute expiration in seconds (configurable in appsettings.json).</summary>
    public int ExpirationSeconds { get; set; } = 60;
}
