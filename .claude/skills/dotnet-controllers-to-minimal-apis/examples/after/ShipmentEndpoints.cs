using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Shipments.Api.Shared;

namespace Shipments.Api.After;

public sealed class ShipmentEndpoints : IEndpointModule
{
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/shipments")
            .WithTags("Shipments")
            .RequireAuthorization();

        group.MapGet("/{number}", GetByNumber)
            .WithName(ShipmentRouteNames.GetByNumber)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/", Search);

        group.MapPost("/", Create)
            .RequireAuthorization(ShipmentPolicies.Write)
            .RequireRateLimiting(ShipmentPolicies.WritesRateLimit)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{number}/cancel", Cancel)
            .RequireAuthorization(ShipmentPolicies.Write)
            .WithRequestValidation<CancelShipmentRequest>()
            .AddEndpointFilter<RequireCarrierHeaderEndpointFilter>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{number}/proof-of-delivery", UploadProofOfDelivery)
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(5 * 1024 * 1024))
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{number}/tracking", GetTracking)
            .AllowAnonymous()
            .CacheOutput(ShipmentPolicies.TrackingCache)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Ok<ShipmentResponse>, NotFound>> GetByNumber(
        string number, ShipmentService shipments, CancellationToken ct)
    {
        var shipment = await shipments.GetAsync(number, ct);
        return shipment is null ? TypedResults.NotFound() : TypedResults.Ok(shipment);
    }

    private static async Task<Ok<PagedResponse<ShipmentResponse>>> Search(
        [AsParameters] ShipmentSearchQuery query, ShipmentService shipments, CancellationToken ct)
    {
        return TypedResults.Ok(await shipments.SearchAsync(query, ct));
    }

    private static async Task<Results<CreatedAtRoute<ShipmentResponse>, Conflict>> Create(
        CreateShipmentRequest request, ShipmentService shipments, CancellationToken ct)
    {
        var shipment = await shipments.CreateAsync(request, ct);
        if (shipment is null)
        {
            return TypedResults.Conflict();
        }

        return TypedResults.CreatedAtRoute(shipment, ShipmentRouteNames.GetByNumber, new { number = shipment.Number });
    }

    private static async Task<Results<NoContent, NotFound>> Cancel(
        string number, CancelShipmentRequest request, ShipmentService shipments, CancellationToken ct)
    {
        return await shipments.CancelAsync(number, request.Reason, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound>> UploadProofOfDelivery(
        string number, IFormFile file, ShipmentService shipments, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await shipments.AttachProofOfDeliveryAsync(number, stream, ct) ? TypedResults.NoContent() : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<TrackingResponse>, NotFound>> GetTracking(
        string number, ShipmentService shipments, CancellationToken ct)
    {
        var shipment = await shipments.GetAsync(number, ct);
        return shipment is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(new TrackingResponse(shipment.Number, shipment.Status));
    }
}
