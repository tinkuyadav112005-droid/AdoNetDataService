using AdoNetDataService.Models;
using AdoNetDataService.Services;
using Microsoft.AspNetCore.Mvc;

namespace AdoNetDataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly CachedCatalogService _service;

    public ProductsController(CachedCatalogService service) => _service = service;

    /// <summary>GET api/products?category=Accessories  (disconnected DataSet, cached)</summary>
    [HttpGet]
    public IActionResult GetCatalog([FromQuery] string? category)
        => Ok(_service.GetCatalog(category));

    /// <summary>GET api/products/3  (connected reader, cached)</summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var product = await _service.GetProductAsync(id);
        return product is null ? NotFound(new { message = $"Product {id} not found." }) : Ok(product);
    }

    /// <summary>POST api/products</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Product product)
    {
        var id = await _service.CreateProductAsync(product);
        product.ProductId = id;
        return CreatedAtAction(nameof(GetById), new { id }, product);
    }

    /// <summary>PUT api/products/3</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] Product product)
    {
        product.ProductId = id;
        return await _service.UpdateProductAsync(product)
            ? NoContent()
            : NotFound(new { message = $"Product {id} not found." });
    }

    /// <summary>DELETE api/products/3</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            return await _service.DeleteProductAsync(id)
                ? NoContent()
                : NotFound(new { message = $"Product {id} not found." });
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547)
        {
            // FK violation: product is referenced by existing order items.
            return Conflict(new { message = "Product is referenced by existing orders and cannot be deleted." });
        }
    }
}
