using Npgsql;
using Testcontainers.PostgreSql;

namespace WorkItemTracker.IntegrationTests.Infrastructure;

/// <summary>
/// One PostgreSQL container for the whole test run, started by the first test class that needs it.
/// Each caller gets its own database name, so test classes never see each other's data.
/// </summary>
/// <remarks>
/// Cleanup is left to Testcontainers' resource reaper (Ryuk) on purpose: xunit 2 has no fixture that ends with
/// the test run, and disposing from a process-exit handler would block on asynchronous work. The reaper removes
/// the container when the test process ends, also when it is killed. Do not turn the reaper off
/// (<c>TESTCONTAINERS_RYUK_DISABLED</c>) for these tests, or the container is left running.
/// </remarks>
internal static class PostgreSqlServer
{
    private static readonly Lazy<Task<PostgreSqlContainer>> Container = new(StartAsync);

    public static async Task<string> GetConnectionStringAsync(string databaseName)
    {
        var container = await Container.Value;

        // The host's startup migration creates this database the first time it connects.
        return new NpgsqlConnectionStringBuilder(container.GetConnectionString()) { Database = databaseName }
            .ConnectionString;
    }

    private static async Task<PostgreSqlContainer> StartAsync()
    {
        // The same major version as docker-compose.yml.
        var container = new PostgreSqlBuilder("postgres:16").Build();
        await container.StartAsync();

        return container;
    }
}
