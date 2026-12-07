using Medallion.Threading;
using Microsoft.EntityFrameworkCore;
using ShippingService.Database;
using ShippingService.Services;

// Program.cs excerpt: every replica runs this at startup.
// AcquireLockAsync (wait, with a timeout) because the second replica must wait, not skip.
// EF Core 9+ already guards MigrateAsync itself; the lock is what protects the seed.
await using (var scope = app.Services.CreateAsyncScope())
{
	var lockProvider = scope.ServiceProvider.GetRequiredService<IDistributedLockProvider>();

	await using (await lockProvider.AcquireLockAsync("startup:database-setup", TimeSpan.FromMinutes(1)))
	{
		var dbContext = scope.ServiceProvider.GetRequiredService<EfCoreDbContext>();
		await dbContext.Database.MigrateAsync();

		var seedService = scope.ServiceProvider.GetRequiredService<SeedService>();
		await seedService.SeedDataAsync();
	}
}
