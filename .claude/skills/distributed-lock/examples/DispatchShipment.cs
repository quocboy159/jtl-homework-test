using ErrorOr;
using Medallion.Threading;
using Microsoft.EntityFrameworkCore;
using ShippingService.Database;
using ShippingService.ExternalApi;
using ShippingService.Services;

namespace ShippingService.Shipments;

internal static class DispatchShipment
{
	internal sealed record DispatchShipmentResponse(
		string Number,
		ShipmentStatus Status,
		DateTime DispatchedAt,
		string DispatchedBy);

	internal sealed class DispatchShipmentHandler(
		EfCoreDbContext dbContext,
		IDistributedLockProvider lockProvider,
		CarrierApiClient carrierApi,
		InstanceInfo instance,
		ILogger<DispatchShipmentHandler> logger)
	{
		public async Task<ErrorOr<DispatchShipmentResponse>> HandleAsync(
			string number,
			CancellationToken cancellationToken)
		{
			await using var handle = await lockProvider.TryAcquireLockAsync(
				$"shipments:{number}",
				TimeSpan.Zero,
				cancellationToken);

			if (handle is null)
			{
				logger.LogInformation("[{Instance}] Shipment {Number} is locked by another request", instance.Name, number);
				return Error.Conflict(description: $"Shipment '{number}' is already being dispatched");
			}

			var shipment = await dbContext.Shipments
				.FirstOrDefaultAsync(s => s.Number == number, cancellationToken);

			if (shipment is null)
			{
				return Error.NotFound(description: $"Shipment '{number}' not found");
			}

			if (shipment.Status is not ShipmentStatus.Processing)
			{
				return Error.Conflict(description: $"Shipment '{number}' is in '{shipment.Status}' status and can't be dispatched");
			}

			await carrierApi.SchedulePickupAsync(shipment, cancellationToken);

			shipment.Status = ShipmentStatus.Dispatched;
			shipment.DispatchedAt = DateTime.UtcNow;
			shipment.DispatchedBy = instance.Name;
			shipment.UpdatedAt = DateTime.UtcNow;

			await dbContext.SaveChangesAsync(cancellationToken);

			logger.LogInformation("[{Instance}] Dispatched shipment {Number}", instance.Name, number);

			return new DispatchShipmentResponse(
				shipment.Number,
				shipment.Status,
				shipment.DispatchedAt.Value,
				shipment.DispatchedBy);
		}
	}

	internal static void MapDispatchShipmentEndpoint(this WebApplication app)
	{
		app.MapPost("/api/shipments/{number}/dispatch", async (
			string number,
			DispatchShipmentHandler handler,
			CancellationToken cancellationToken) =>
		{
			var response = await handler.HandleAsync(number, cancellationToken);
			return response.Match(Results.Ok, errors => errors.ToProblem());
		});
	}
}
