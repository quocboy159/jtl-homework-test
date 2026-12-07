using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Modules.Common.Features.Handlers;
using Modules.Shipments.Domain.Enums;
using Modules.Shipments.Infrastructure.Database;

namespace Modules.Shipments.Features.Features.UpdateShipmentStatus;

internal sealed class UpdateShipmentStatusHandler(
	ShipmentsDbContext context,
	ILogger<UpdateShipmentStatusHandler> logger) : IHandler
{
	public async Task<ErrorOr<Success>> HandleAsync(string shipmentNumber, ShipmentStatus status, CancellationToken cancellationToken)
	{
		var shipment = await context.Shipments
			.Where(x => x.Number == shipmentNumber)
			.FirstOrDefaultAsync(cancellationToken);

		if (shipment is null)
		{
			logger.LogDebug("Shipment with number {ShipmentNumber} not found", shipmentNumber);
			return Error.NotFound("Shipment.NotFound", $"Shipment with number '{shipmentNumber}' not found");
		}

		shipment.Status = status;

		await context.SaveChangesAsync(cancellationToken);

		logger.LogInformation("Updated state of shipment {ShipmentNumber} to {NewState}", shipmentNumber, status);

		return Result.Success;
	}
}
