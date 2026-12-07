using System.Text.Json;
using AutoMapper;
using AutoMapper.QueryableExtensions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shipments.After;
using Shipments.Before;
using Shipments.Domain;
using Shipments.Domain.Contracts;
using Xunit;

namespace Shipments.Parity.Tests;

// Temporary: delete this file together with the AutoMapper profile when the migration is done.
public sealed class ShipmentMappingParityTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly IMapper _mapper = new MapperConfiguration(c => c.AddProfile<ShipmentProfile>()).CreateMapper();
    private ShipmentsDbContext _context = null!;

    public async ValueTask InitializeAsync()
    {
        await _connection.OpenAsync();
        _context = new ShipmentsDbContext(new DbContextOptionsBuilder<ShipmentsDbContext>().UseSqlite(_connection).Options);
        await _context.Database.EnsureCreatedAsync();

        _context.Shipments.Add(Shipment.Create("10000001", "ORD-1",
            new Address { Street = "Main 1", City = "Kyiv", Zip = "01001" }, "DHL", "a@example.com",
            [("Laptop", 1), ("Mouse", 2)], new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc)));
        _context.Shipments.Add(Shipment.Create("10000002", "ORD-2",
            new Address { Street = "Main 2", City = "Lviv", Zip = "79000" }, "UPS", "b@example.com",
            [], new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc)));
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Select_projection_returns_the_same_json_as_ProjectTo()
    {
        var expected = await _context.Shipments.OrderBy(s => s.Number)
            .ProjectTo<ShipmentResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(TestContext.Current.CancellationToken);

        var actual = await _context.Shipments.OrderBy(s => s.Number)
            .Select(ShipmentProjections.ToResponse)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
    }

    [Fact]
    public async Task Summary_projection_returns_the_same_json_as_ProjectTo()
    {
        var expected = await _context.Shipments.OrderBy(s => s.Number)
            .ProjectTo<ShipmentSummaryResponse>(_mapper.ConfigurationProvider)
            .ToListAsync(TestContext.Current.CancellationToken);

        var actual = await _context.Shipments.OrderBy(s => s.Number)
            .Select(ShipmentProjections.ToSummary)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(JsonSerializer.Serialize(expected), JsonSerializer.Serialize(actual));
    }

    [Fact]
    public async Task In_memory_ToResponse_returns_the_same_json_as_IMapper_Map()
    {
        var shipment = await _context.Shipments.Include(s => s.Items)
            .FirstAsync(s => s.Number == "10000001", TestContext.Current.CancellationToken);

        Assert.Equal(
            JsonSerializer.Serialize(_mapper.Map<ShipmentResponse>(shipment)),
            JsonSerializer.Serialize(shipment.ToResponse()));
    }

    public async ValueTask DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
