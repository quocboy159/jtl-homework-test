using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace WorkItemTracker.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the whole service against PostgreSQL. Each test class gets its own factory and therefore its own
/// database on the shared container; the host migrates it when it starts, as in production.
/// </summary>
public sealed class WorkItemTrackerFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private string? _connectionString;

    public async Task InitializeAsync() =>
        _connectionString = await PostgreSqlServer.GetConnectionStringAsync($"test_{Guid.NewGuid():N}");

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting(
            "ConnectionStrings:WorkItemTracker",
            _connectionString ?? throw new InvalidOperationException("The test database is not ready yet."));
}
