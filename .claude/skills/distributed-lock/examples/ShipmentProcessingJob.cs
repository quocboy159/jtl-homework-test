using Medallion.Threading;
using Microsoft.EntityFrameworkCore;
using ShippingService.Database;
using ShippingService.ExternalApi;
using ShippingService.Services;

namespace ShippingService.BackgroundJobs;

/// <summary>
/// Picks up new shipments and sends them to the warehouse.
/// Every instance runs this job, but the distributed lock lets only one of them do the work at a time.
/// </summary>
public sealed class ShipmentProcessingJob(
	IServiceScopeFactory scopeFactory,
	IDistributedLockProvider lockProvider,
	InstanceInfo instance,
	ILogger<ShipmentProcessingJob> logger) : BackgroundService
{
	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);
	private const int BatchSize = 20;

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		using var timer = new PeriodicTimer(Interval);

		while (await timer.WaitForNextTickAsync(stoppingToken))
		{
			try
			{
				await ProcessShipmentsAsync(stoppingToken);
			}
			catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "[{Instance}] Shipment processing job failed", instance.Name);
			}
		}
	}

	private async Task ProcessShipmentsAsync(CancellationToken stoppingToken)
	{
		await using var handle = await lockProvider.TryAcquireLockAsync(
			"jobs:shipment-processing",
			TimeSpan.Zero,
			stoppingToken);

		if (handle is null)
		{
			logger.LogInformation("[{Instance}] Skipped: another instance is running the shipment processing job", instance.Name);
			return;
		}

		using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, handle.HandleLostToken);
		var cancellationToken = cts.Token;

		try
		{
			await using var scope = scopeFactory.CreateAsyncScope();
			var dbContext = scope.ServiceProvider.GetRequiredService<EfCoreDbContext>();
			var warehouseApi = scope.ServiceProvider.GetRequiredService<WarehouseApiClient>();

			var shipments = await dbContext.Shipments
				.Where(s => s.Status == ShipmentStatus.Created)
				.OrderBy(s => s.CreatedAt)
				.Take(BatchSize)
				.ToListAsync(cancellationToken);

			logger.LogInformation("[{Instance}] Acquired the job lock, processing {Count} new shipments",
				instance.Name, shipments.Count);

			foreach (var shipment in shipments)
			{
				await warehouseApi.SendForPackingAsync(shipment, cancellationToken);

				shipment.Status = ShipmentStatus.Processing;
				shipment.UpdatedAt = DateTime.UtcNow;

				await dbContext.SaveChangesAsync(cancellationToken);
			}
		}
		catch (OperationCanceledException) when (handle.HandleLostToken.IsCancellationRequested)
		{
			logger.LogWarning("[{Instance}] Lost the job lock, stopping the batch", instance.Name);
		}
	}
}
