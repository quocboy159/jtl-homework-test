using Check.Api;
using Check.Data;
using Check.Features;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_2;
});

builder.Services.AddLocalization();
builder.Services.AddValidation();

builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("Microsoft.AspNetCore")
        .AddConsoleExporter());

builder.Services.AddResponseCompression();
builder.Services.AddRequestDecompression();
builder.Services.Configure<ZstandardCompressionProviderOptions>(options =>
{
    options.CompressionOptions = new System.IO.Compression.ZstandardCompressionOptions { Quality = 6 };
});

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlite("Data Source=check.db"));
builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseSqlServer("Server=.;Database=Catalog;Trusted_Connection=True", o => o.UseCompatibilityLevel(170)));

var app = builder.Build();

app.UseResponseCompression();
app.MapOpenApi();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.EnsureDeletedAsync();
    await db.Database.EnsureCreatedAsync();

    var alice = new Customer { Name = "Alice", Address = new Address { City = "Berlin", PostalCode = "10115" } };
    var bob = new Customer { Name = "Bob", Address = new Address { City = "Paris", PostalCode = "75001" } };
    db.Customers.AddRange(alice, bob);
    db.Orders.AddRange(
        new Order { Number = "ORD-001", Customer = alice, Amount = 99.99m, Lines = [new OrderLine { Sku = "SKU-1", Quantity = 1 }] },
        new Order { Number = "ORD-002", Customer = alice, Amount = 15m },
        new Order { Number = "ORD-003", Customer = bob, Amount = 250m });
    await db.SaveChangesAsync();
    db.Shipments.AddRange(
        new Check.Data.Shipment { Number = "SHP-001", OrderId = 1, Carrier = "DHL" },
        new Check.Data.Shipment { Number = "SHP-999", OrderId = null, Carrier = "UPS" });
    await db.SaveChangesAsync();
}

app.MapGet("/health", [ShortCircuit] () => "Healthy");

app.MapGet("/orders/reconciliation", (AppDbContext db, CancellationToken ct) => Queries.GetReconciliationAsync(db, ct));
app.MapGet("/customers/top", async (AppDbContext db, CancellationToken ct) => (await Queries.GetTopCustomerAsync(db, ct))?.Name);
app.MapGet("/orders/smallest", async (AppDbContext db, CancellationToken ct) => (await Queries.GetSmallestOrderAsync(db, ct))?.Number);

app.MapPost("/orders", async (CreateOrderRequest request, AppDbContext db, CancellationToken ct) =>
{
    db.Orders.Add(new Order { Number = request.Number, CustomerId = request.CustomerId, Amount = request.Amount });
    await db.SaveChangesAsync(ct);
    return Results.Created($"/orders/{request.Number}", request);
});

app.MapPost("/shipments/schedule", (ScheduleShipmentRequest request) => Results.Ok(request.OrderNumber));

app.MapMethods("/orders/search", ["QUERY"], (CreateOrderRequest request) => request.Number);

app.MapGet("/features", () => new
{
    Skus = LanguageFeatures.CollectionArguments(["a", "A", "b"]),
    Shippable = LanguageFeatures.FindShippable([
        new("SHP-1", [new("SKU-001", 1, false)]),
        new("SHP-2", [new("SKU-002", 1, true)]),
        new("SHP-3", [new("SKU-003", 0, false)]),
        new("SHP-4", [new("SKU-004", 1, false)])]).Select(s => s.Number),
    Indexed = LanguageFeatures.Indexer(new("SHP-1", [new("SKU-001", 1, false)]))
});

app.Run();
