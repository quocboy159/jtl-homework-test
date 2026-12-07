using Medallion.Threading;
using Medallion.Threading.Postgres;
using Medallion.Threading.Redis;
using StackExchange.Redis;

// ReSharper disable once CheckNamespace
namespace Microsoft.Extensions.DependencyInjection;

public static class DistributedLockingDiExtensions
{
	// "DistributedLocking:Provider" = "Redis" (default) or "Postgres".
	// Handlers depend only on IDistributedLockProvider, so switching backends is a config change.
	public static IServiceCollection AddDistributedLocking(this IServiceCollection services, IConfiguration configuration)
	{
		var provider = configuration["DistributedLocking:Provider"];

		if (string.Equals(provider, "Postgres", StringComparison.OrdinalIgnoreCase))
		{
			var connectionString = configuration.GetConnectionString("Postgres")!;

			services.AddSingleton<IDistributedLockProvider>(_ =>
				new PostgresDistributedSynchronizationProvider(connectionString));

			return services;
		}

		var redisConnectionString = configuration.GetConnectionString("Redis")!;

		services.AddSingleton<IConnectionMultiplexer>(_ =>
			ConnectionMultiplexer.Connect(redisConnectionString));

		services.AddSingleton<IDistributedLockProvider>(sp =>
		{
			var connection = sp.GetRequiredService<IConnectionMultiplexer>();
			return new RedisDistributedSynchronizationProvider(connection.GetDatabase());
		});

		return services;
	}
}
