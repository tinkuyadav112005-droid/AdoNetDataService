using AdoNetDataService.Data;
using AdoNetDataService.Models;
using AdoNetDataService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Memory cache + configurable expiration ("Cache:ExpirationSeconds")
builder.Services.AddMemoryCache();
builder.Services.Configure<CacheSettings>(builder.Configuration.GetSection("Cache"));

builder.Services.AddScoped<IProductRepository, ProductRepository>();
// Singleton so the cache invalidation token is shared across requests.
builder.Services.AddSingleton<CachedCatalogService>(sp =>
    ActivatorUtilities.CreateInstance<CachedCatalogService>(sp));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();
