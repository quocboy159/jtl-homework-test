# Testing Wolverine messaging

Recipes measured with WolverineFx 6.64.0, xUnit 2.9, `WebApplicationFactory<Program>` and Testcontainers
RabbitMQ and PostgreSQL (Nov 2026).

## What to test

| Test | Kind | Proves |
|---|---|---|
| Use case (decrease stock, insufficient stock, unknown product, already processed) | Integration through DI, or unit | Business rules |
| Event published like production reaches the handler | Integration, real broker | Discovery, routing, interop, serialization, service location |
| Same event twice changes state once | Integration, real broker | Idempotency |
| Business failure is acknowledged, not retried | Integration, real broker | No exception escapes the handler |
| Unreadable message lands in the named error queue | Integration, real broker | Dead letter wiring |

Calling `ShipmentCreatedHandler.HandleAsync` directly in a unit test is fine for mapping, but it can't catch
the failures that matter here (handler not discovered, missing `DefaultIncomingMessage`, service location
errors). Those only show up when a message travels through RabbitMQ.

## Publishing like the real publisher

When the publisher is still on MassTransit, start a small MassTransit bus in the test fixture. The
consuming service has no MassTransit left; the test project references `MassTransit.RabbitMQ` to play
the publisher.

```csharp
_shipmentsBus = Bus.Factory.CreateUsingRabbitMq(cfg => cfg.Host(new Uri(_rabbitContainer.GetConnectionString())));
await _shipmentsBus.StartAsync();
// DisposeAsync: await _shipmentsBus.StopAsync();
```

Start the app host first (`CreateClient()` or `Services`), so `AutoProvision` has bound the queue before
the first publish. A message published to an exchange with no bound queue is gone.

## Waiting with a tracked session

```csharp
public Task<ITrackedSession> PublishShipmentCreatedAndWaitAsync(ShipmentCreatedEvent @event)
{
    var host = Services.GetRequiredService<IHost>();

    return host.TrackActivity()
        .IncludeExternalTransports()
        .Timeout(TimeSpan.FromSeconds(30))
        .WaitForMessageToBeReceivedAt<ShipmentCreatedEvent>(host)
        .ExecuteAndWaitAsync((IMessageContext _) => _shipmentsBus.Publish(@event));
}
```

Measured, message published by a MassTransit bus:

| Session setup | Result |
|---|---|
| `IncludeExternalTransports()` only | Returned at once, 0 messages executed, no error |
| `WaitForMessageToBeReceivedAt<T>(host)` | Waited, 1 executed |
| Both | Waited, 1 executed |

- `WebApplicationFactory.Services.GetRequiredService<IHost>()` gives the `IHost` that
  `WaitForMessageToBeReceivedAt` needs.
- Default timeout is 5 s (docs). The first message compiles the handler in Dynamic mode; use 30 s.
- The session throws if any handler threw during it. A business failure that returns normally passes;
  that is the assertion that it was not retried. For error-path tests add `.DoNotAssertOnExceptionsDetected()`
  and assert on the dead letter queue.
- Results: `session.Executed.SingleMessage<T>()`, `session.Executed.MessagesOf<T>()`,
  `session.AllRecordsInOrder()` (prints every send, receive, execute and failure, good for debugging).
- Duplicate test: publish the same event twice, each with its own tracked session, then assert the state.
- Messages Wolverine sends itself: `host.InvokeMessageAndWaitAsync(msg)` or `host.SendMessageAndWaitAsync(msg)`.

## Asserting on the error queue

No tracked condition exists for "landed in a RabbitMQ queue". Poll the queue depth with a deadline:

```csharp
var before = await Factory.GetQueueDepthAsync(errorQueue);
await Factory.PublishRawToExchangeAsync(exchange, "not json");
await StockWebApplicationFactory.WaitForConditionAsync(async () => await Factory.GetQueueDepthAsync(errorQueue) == before + 1);
```

`GetQueueDepthAsync` uses `RabbitMQ.Client` `QueueDeclarePassiveAsync(queue).MessageCount` (see
`examples/StockWebApplicationFactory.cs`). Polling with a deadline is fine; a fixed `Task.Delay` is not.

## HTTP-only tests without a broker

```csharp
builder.ConfigureServices(services => services.DisableAllExternalWolverineTransports());
```

Wolverine then stubs every external transport and doesn't connect to RabbitMQ. Use it for endpoint tests
that don't care about messaging, never for the messaging tests themselves. `services.RunWolverineInSoloMode()`
matters only with durable message storage; not needed here.

## Several hosts in one test process

- Measured: four `WebApplicationFactory` fixtures running in parallel, each with its own containers, and
  connection strings set with `Environment.SetEnvironmentVariable`, overwrote each other: hosts talked to
  the wrong RabbitMQ and tracked sessions timed out. Pass settings per host instead:

```csharp
protected override void ConfigureWebHost(IWebHostBuilder builder)
{
    builder.UseSetting("ConnectionStrings:RabbitMq", _rabbit.GetConnectionString());
    builder.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
}
```

  or keep one shared collection fixture (the microservices template does this).
- The application assembly is cached per process (docs). Hosts for different services in one test
  project should set `opts.ApplicationAssembly` or `IncludeAssembly` explicitly.

## Startup and code generation

- Since 6.0 the default `TypeLoadMode.Dynamic` needs `WolverineFx.RuntimeCompilation`; without it the
  host throws at startup.
- In Dynamic mode, handler code is generated on the first message, so code generation errors (service
  location not allowed) show up as a dead-lettered first message, not as a startup failure. The integration
  test through the broker is what catches them.
- Production images can pre-generate code (`dotnet run -- codegen write`, `TypeLoadMode.Static`) and drop
  the Roslyn dependency. That needs `return await app.RunJasperFxCommands(args);` in `Program.cs`, and then
  test fixtures need `JasperFxEnvironment.AutoStartHost = true` (docs). Optional; not needed to start.
