using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Modules.Common.Features.Handlers;
using Modules.Shipments.Features.Features.CreateShipment;
using Modules.Shipments.Features.Features.Shared.Responses;
using Modules.Shipments.Infrastructure.Database;

namespace Modules.Shipments.Features.Features.GetShipmentByNumber;

internal sealed class GetShipmentByNumberHandler(
	ShipmentsDbContext dbContext,
	ILogger<GetShipmentByNumberHandler> logger) : IHandler
{
	public async Task<ShipmentResponse?> HandleAsync(string shipmentNumber, CancellationToken cancellationToken)
	{
		var shipment = await dbContext.Shipments
			.Include(x => x.Items)
			.FirstOrDefaultAsync(x => x.Number == shipmentNumber, cancellationToken);

		if (shipment is null)
		{
			logger.LogDebug("Shipment with number {ShipmentNumber} not found", shipmentNumber);
			return null;
		}

		return shipment.MapToResponse();
	}
}
