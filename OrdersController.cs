using AdoNetDataService.Models;
using AdoNetDataService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AdoNetDataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly CachedCatalogService _service;

    public OrdersController(CachedCatalogService service) => _service = service;

    /// <summary>
    /// POST api/orders
    /// Multi-table transaction: updates stock, inserts the order and its items atomically.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateOrderRequest request)
    {
        try
        {
            var result = await _service.CreateOrderAsync(request);
            return Created($"api/orders/{result.OrderId}", result);
        }
        catch (InvalidOperationException ex)
        {
            // Business rule failure (e.g. insufficient stock) -- transaction was rolled back.
            return BadRequest(new { message = ex.Message });
        }
    }
}
