using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;
using Shipments.Api.Shared;

namespace Shipments.Api.Before;

[ApiController]
[Route("api/shipments")]
[Authorize]
[Produces("application/json")]
public sealed class ShipmentsController(ShipmentService shipments) : ControllerBase
{
    [HttpGet("{number}", Name = ShipmentRouteNames.GetByNumber)]
    [ProducesResponseType<ShipmentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ShipmentResponse>> GetByNumber(string number, CancellationToken ct)
    {
        var shipment = await shipments.GetAsync(number, ct);
        return shipment is null ? NotFound() : Ok(shipment);
    }

    [HttpGet]
    [ProducesResponseType<PagedResponse<ShipmentResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] ShipmentSearchQuery query, CancellationToken ct)
    {
        return Ok(await shipments.SearchAsync(query, ct));
    }

    [HttpPost]
    [Authorize(Policy = ShipmentPolicies.Write)]
    [EnableRateLimiting(ShipmentPolicies.WritesRateLimit)]
    [ProducesResponseType<ShipmentResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateShipmentRequest request, CancellationToken ct)
    {
        var shipment = await shipments.CreateAsync(request, ct);
        if (shipment is null)
        {
            return Conflict();
        }

        return CreatedAtRoute(ShipmentRouteNames.GetByNumber, new { number = shipment.Number }, shipment);
    }

    [HttpPost("{number}/cancel")]
    [Authorize(Policy = ShipmentPolicies.Write)]
    [ServiceFilter<RequireCarrierHeaderFilter>]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(string number, CancelShipmentRequest request, CancellationToken ct)
    {
        return await shipments.CancelAsync(number, request.Reason, ct) ? NoContent() : NotFound();
    }

    [HttpPost("{number}/proof-of-delivery")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadProofOfDelivery(string number, IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await shipments.AttachProofOfDeliveryAsync(number, stream, ct) ? NoContent() : NotFound();
    }

    [HttpGet("{number}/tracking")]
    [AllowAnonymous]
    [OutputCache(PolicyName = ShipmentPolicies.TrackingCache)]
    [ProducesResponseType<TrackingResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTracking(string number, CancellationToken ct)
    {
        var shipment = await shipments.GetAsync(number, ct);
        return shipment is null ? NotFound() : Ok(new TrackingResponse(shipment.Number, shipment.Status));
    }
}
