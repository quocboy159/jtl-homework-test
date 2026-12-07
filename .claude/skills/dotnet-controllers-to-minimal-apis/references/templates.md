# The free modular monolith template

The template already uses Minimal APIs, so there are no controllers to migrate in it. Use this page when
you move a controller-based service into the template, or migrate a repo that was generated from it and
later got controllers. If the repo changed since it was generated, trust the repo.

## Layout

| Part | Where |
|---|---|
| Host | `ModularMonolith.Host/Program.cs` calls `AddWebHostInfrastructure()` (`Extensions/HostDiExtensions.cs`) and `app.MapCarter()` |
| Modules | `Carriers`, `Shipments`, `Stocks`, each with `Modules.<M>.Domain`, `.Infrastructure`, `.Features`, `.PublicApi` |
| Shared | `Common/Modules.Common.Features` (`EndpointResultsExtensions.ToProblem()` for ErrorOr errors) |
| One endpoint | `Shipments/Modules.Shipments.Features/Features/<UseCase>/<UseCase>.cs`: request record + a Carter `ICarterModule` |
| Handler | `<UseCase>.Handler.cs`, an interface + class registered by `RegisterHandlersFromAssemblyContaining` |
| Validator | `<UseCase>.Validators.cs`, FluentValidation `AbstractValidator<T>`, registered with `AddValidatorsFromAssembly` in the module's `DependencyInjection.cs` |
| OpenAPI | Built-in `AddOpenApi()` + `MapOpenApi()` (`/openapi/v1.json`), Swagger UI on top, both in Development |
| JSON | `Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>` with `JsonStringEnumConverter` |

## How a migrated action looks there

Follow the template's convention, not this skill's `IEndpointModule`. The shape below is the
template's `UpdateShipmentStatus` endpoint with the cancel use case's names (placeholders, not compiled):

```csharp
public class CancelShipmentEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/shipments/{shipmentNumber}/cancel", Handle);
    }

    private static async Task<IResult> Handle(
        [FromRoute] string shipmentNumber,
        [FromBody] CancelShipmentRequest request,
        IValidator<CancelShipmentRequest> validator,
        ICancelShipmentHandler handler,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
        {
            return Results.ValidationProblem(validationResult.ToDictionary());
        }

        var response = await handler.HandleAsync(shipmentNumber, request.Reason, cancellationToken);
        if (response.IsError)
        {
            return response.Errors.ToProblem();
        }

        return Results.NoContent();
    }
}
```

- One `ICarterModule` per use case, full route in each `Map*` call, `IResult` return type, validation
  inside the handler method, ErrorOr errors through `ToProblem()`. Keep all of that.
- Carter 10.0.0 targets net10.0 and depends on FluentValidation 12.1+; `ICarterModule.AddRoutes` is
  unchanged (compiled on SDK 10.0.401). Carter 11.0.0 targets net11.0.
- `ToProblem()` returns a ValidationProblem with the mapped status for every error type. A controller
  that returned `NotFound()` with a plain ProblemDetails body now returns `errors` too; note it.
- Copy the controller's `[Authorize]` as `.RequireAuthorization()` on each `Map*` call. Add `.WithTags("Shipments")`
  if the controller's tag must survive; template endpoints don't set tags.
- If controllers live in the host temporarily, register MVC JSON options with the same
  `JsonStringEnumConverter`, or enums change between the two styles.
- No tests ship with the template; capture before responses and point to dotnet-write-integration-tests.
