using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DotNet.Testcontainers.Images;
using MassTransit;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using RabbitMQ.Client;
using Respawn;
using ShipmentService.PublicApi;
using StockService.Domain.Entities;
using StockService.Infrastructure.Database;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Wolverine;
using Wolverine.Tracking;

namespace StockService.Tests.Integration.Configuration;

public class StockWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestSigningKey = "stock-service-integration-tests-signing-key-0123456789";
    public const string Issuer = "shipping-api";
    public const string Audience = "shipping-api-clients";

    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder(new DockerImage("postgres:latest"))
        .Build();

    private readonly RabbitMqContainer _rabbitContainer = new RabbitMqBuilder(new DockerImage("rabbitmq:3-management"))
        .Build();

    private NpgsqlConnection _dbConnection = null!;
    private IBusControl _shipmentsBus = null!;
    private Respawner _respawner = null!;

    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgresContainer.StartAsync(), _rabbitContainer.StartAsync());

        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production");
        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", _postgresContainer.GetConnectionString());
        Environment.SetEnvironmentVariable("ConnectionStrings__RabbitMq", _rabbitContainer.GetConnectionString());
        Environment.SetEnvironmentVariable("AuthConfiguration__Key", TestSigningKey);
        Environment.SetEnvironmentVariable("AuthConfiguration__Issuer", Issuer);
        Environment.SetEnvironmentVariable("AuthConfiguration__Audience", Audience);

        Client = CreateClient();

        // Shipments stays on MassTransit: publish through a real MassTransit bus, exactly as it does
        _shipmentsBus = Bus.Factory.CreateUsingRabbitMq(cfg => cfg.Host(new Uri(_rabbitContainer.GetConnectionString())));
        await _shipmentsBus.StartAsync();

        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
            await db.Database.MigrateAsync();
        }

        _dbConnection = new NpgsqlConnection(_postgresContainer.GetConnectionString());
        await _dbConnection.OpenAsync();
        _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
        {
            SchemasToInclude = ["stocks"],
            TablesToIgnore = [new Respawn.Graph.Table("stocks", DbConsts.MigrationHistoryTableName)],
            DbAdapter = DbAdapter.Postgres
        });
    }

    public new async Task DisposeAsync()
    {
        await _shipmentsBus.StopAsync();
        await _dbConnection.DisposeAsync();
        await _postgresContainer.DisposeAsync();
        await _rabbitContainer.DisposeAsync();
    }

    public async Task ResetDatabaseAsync() => await _respawner.ResetAsync(_dbConnection);

    public async Task SeedProductStockAsync(string productName, int quantity)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        db.ProductStocks.Add(new ProductStock
        {
            Id = Guid.NewGuid(),
            ProductName = productName,
            AvailableQuantity = quantity,
            LastUpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    public async Task<int?> GetAvailableQuantityAsync(string productName)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StocksDbContext>();
        var stock = await db.ProductStocks.AsNoTracking().FirstOrDefaultAsync(x => x.ProductName == productName);
        return stock?.AvailableQuantity;
    }

    // Waits until the Wolverine handler has finished with the message, with no fixed sleeps
    public Task<ITrackedSession> PublishShipmentCreatedAndWaitAsync(ShipmentCreatedEvent @event)
    {
        var host = Services.GetRequiredService<IHost>();

        return host.TrackActivity()
            .IncludeExternalTransports()
            .Timeout(TimeSpan.FromSeconds(30))
            .WaitForMessageToBeReceivedAt<ShipmentCreatedEvent>(host)
            .ExecuteAndWaitAsync((IMessageContext _) => _shipmentsBus.Publish(@event));
    }

    public async Task PublishRawToExchangeAsync(string exchange, string body)
    {
        var factory = new ConnectionFactory { Uri = new Uri(_rabbitContainer.GetConnectionString()) };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        var properties = new BasicProperties { ContentType = "application/vnd.masstransit+json", Persistent = true };
        await channel.BasicPublishAsync(exchange, string.Empty, mandatory: false, properties, Encoding.UTF8.GetBytes(body));
    }

    public async Task<uint> GetQueueDepthAsync(string queue)
    {
        var factory = new ConnectionFactory { Uri = new Uri(_rabbitContainer.GetConnectionString()) };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        var result = await channel.QueueDeclarePassiveAsync(queue);
        return result.MessageCount;
    }

    public string GenerateToken(params string[] claimTypes)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, "user@example.com"),
            new("userid", "test-user"),
            new("role", "admin"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(claimTypes.Select(claimType => new Claim(claimType, "true")));

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static async Task WaitForConditionAsync(Func<Task<bool>> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(20));
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
            {
                return;
            }

            await Task.Delay(200);
        }

        throw new TimeoutException("Condition was not met within the allotted time.");
    }
}
