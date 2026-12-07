# Replacing pipeline behaviors

A behavior wraps every `Send`. Once a use case calls its handler directly, its behaviors stop running.
Replace each behavior for that use case in the same commit that migrates it, then delete the behavior
class when no `IRequest` is left.

## Decision table

| Behavior | Replace with | Notes |
|---|---|---|
| Validation (FluentValidation) | `ValidationFilter<TRequest>` endpoint filter, or an explicit `validator.ValidateAsync` call in the endpoint | Pick the one the repo already uses. Non-HTTP callers call the validator themselves |
| Logging / timing | Nothing, or one log line in the handler | ASP.NET Core already logs requests; OpenTelemetry `http.server.request.duration` covers timing. Add a decorator only if you really need per-handler logs |
| Transaction / unit of work | Nothing for a single `SaveChangesAsync` (it is already atomic). Explicit transaction in the few handlers with 2+ saves | `examples/TransactionExtensions.cs` |
| Caching | `HybridCache` or output caching on the endpoint | Keep cache keys where the behavior built them |
| Exception handling | `IExceptionHandler` + `AddProblemDetails()` | One place for the whole app, not per handler |
| Authorization | `RequireAuthorization(policy)` on the endpoint or route group; resource checks inside the handler | Never drop an authorization behavior without moving every check. Run `/security-review` after |
| Performance warning ("slow request") | Metrics and traces; or a decorator | |
| Idempotency, retry | Endpoint filter (idempotency key) or Polly on the outgoing call | |

## Validation as an endpoint filter

```csharp
app.MapPost("/api/shipments/{shipmentNumber}/update-status", Handle)
    .AddEndpointFilter<ValidationFilter<UpdateShipmentStatusRequest>>();
```

- The filter resolves `IValidator<TRequest>` with `GetRequiredService`: a missing validator fails loudly
  instead of skipping validation.
- It returns `Results.ValidationProblem(result.ToDictionary())`: 400, `application/problem+json`, errors
  keyed by property name (measured with TestServer). A behavior that converted failures to your Result
  type may have produced a different body. Compare one response before and after.
- Validators written for the command (`AbstractValidator<UpdateShipmentStatusCommand>`) move to the
  request type. Rules on route values move to a route constraint or into the handler.
- Apply it to a route group (`group.AddEndpointFilter(...)`) only if every endpoint in the group binds
  the same request type; otherwise attach it per endpoint.
- `AddValidatorsFromAssembly(assembly, includeInternalTypes: true)` if validators are `internal`.
- .NET 10 also has built-in Minimal API validation (`builder.Services.AddValidation()`), but it
  validates DataAnnotations, not FluentValidation. Don't mix the two in one migration.

## Explicit transaction for handlers with several saves

```csharp
return await context.ExecuteInTransactionAsync(async ct =>
{
    // first SaveChangesAsync, second SaveChangesAsync ...
    return result;
}, cancellationToken);
```

- Uses `CreateExecutionStrategy().ExecuteAsync(...)`. With `EnableRetryOnFailure`, a plain
  `BeginTransactionAsync` throws "The configured execution strategy ... does not support
  user-initiated transactions" (EF Core docs, Connection Resiliency).
- The retrying strategy re-runs the whole lambda on a transient error: load the data inside it.
- Rolls back when the result is an error, so behavior matches a `TransactionBehavior` that only
  committed on success.
- A transaction covers one `DbContext`. Calls into another module's API run on that module's context and
  are not inside it; that was already true with the behavior. Use an outbox for cross-module consistency.

## Decorators (only when you need MediatR-style wrapping everywhere)

Concrete handler classes with different method signatures can't be decorated generically. Decorators
need one shared generic interface:

```csharp
public interface IHandler<in TRequest, TResponse>
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

services.Scan(scan => scan.FromAssemblyOf<GetShipmentStatusQuery>()
    .AddClasses(c => c.AssignableTo(typeof(IHandler<,>)).Where(t => !t.IsGenericTypeDefinition), publicOnly: false)
    .AsImplementedInterfaces()
    .WithScopedLifetime());
services.Decorate(typeof(IHandler<,>), typeof(LoggingHandlerDecorator<,>));
```

- Scrutor 7.0.0 (MIT, net8.0/net10.0) `Decorate` works with open generics (measured).
- Without the `!t.IsGenericTypeDefinition` filter the scan also registers the open generic decorator
  as a handler for every `IHandler<,>` (measured: an extra `IHandler<TRequest,TResponse>` registration).
- `Decorate` must run after the handlers are registered; it throws when nothing matches.
- The last `Decorate` call is the outermost wrapper. MediatR ran behaviors in registration order with
  the first registered outermost. Reverse the list when you port several behaviors.
- This shape brings back some of MediatR's indirection (every handler behind one interface). Choose it
  only if the team wants decorators; `examples/GenericHandlerDecorators.cs`.

## Non-HTTP callers

A background job or consumer that used `mediator.Send` got validation, logging and the transaction from
behaviors. After the move it gets none of them from endpoint filters. Options:
- call the validator explicitly in the job before calling the handler;
- move the check into the handler when every caller needs it;
- use the decorator shape above if there are many such callers.
