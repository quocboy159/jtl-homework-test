using Carter;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Modules.Common.Features;
using Modules.Common.Features.Validation;
using Modules.Shipments.Domain.Enums;

namespace Modules.Shipments.Features.Features.UpdateShipmentStatus;

public sealed record UpdateShipmentStatusRequest(ShipmentStatus Status);

public class UpdateShipmentStatusEndpoint : ICarterModule
{
	public void AddRoutes(IEndpointRouteBuilder app)
	{
		app.MapPost("/api/shipments/{shipmentNumber}/update-status", Handle)
			.AddEndpointFilter<ValidationFilter<UpdateShipmentStatusRequest>>();
	}

	private static async Task<IResult> Handle(
		[FromRoute] string shipmentNumber,
		[FromBody] UpdateShipmentStatusRequest request,
		UpdateShipmentStatusHandler handler,
		CancellationToken cancellationToken)
	{
		var response = await handler.HandleAsync(shipmentNumber, request.Status, cancellationToken);
		if (response.IsError)
		{
			return response.Errors.ToProblem();
		}

		return Results.NoContent();
	}
}
