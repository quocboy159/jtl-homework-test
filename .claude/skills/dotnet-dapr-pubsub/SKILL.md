---
name: dotnet-dapr-pubsub
description: >
  Add Dapr pub/sub to .NET services without losing messages: DaprClient.PublishEventAsync after
  SaveChanges, UseCloudEvents and MapSubscribeHandler, WithTopic/[Topic] with a dead letter topic, the
  subscriber answer contract (200, RETRY, DROP, 404), durable RabbitMQ or Redis component YAML,
  Resiliency retries, idempotent subscribers, app API token, dapr run in slim mode, Aspire sidecars,
  and tests without a sidecar.
  USE FOR: "add Dapr pub/sub", "publish an event with Dapr", "Dapr subscriber not called", "Topic
  attribute", "Dapr RabbitMQ component", "dead letter topic", "Dapr resiliency", "dapr run", "Dapr with
  Aspire", "messages lost with Dapr", "event processed twice", "test a Dapr subscriber".
  DO NOT USE FOR: Dapr state, actors, workflows or service invocation, the transactional outbox,
  MassTransit (use dotnet-masstransit-messaging), Wolverine (use dotnet-wolverine-messaging), choosing
  sync vs async (use dotnet-choose-communication-style), or Aspire setup itself (use dotnet-add-aspire).
---

# Dapr Pub/Sub for .NET Services

Examples compile on .NET 10 (SDK 10.0.401) with Dapr.AspNetCore 1.19.1, EF Core 10 and Npgsql, against
small stand-in entities; the 9 tests in `examples/SubscriberTests.cs` pass on PostgreSQL 17. Status codes,
retry counts and queue behavior below were measured with Dapr CLI and runtime 1.19.1 (`dapr init --slim`)
and RabbitMQ 3. `examples/AppHost.cs` was run on Aspire 13.6.5.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find the contracts project other services already reference
   (`*.PublicApi`, `*.Contracts`), how endpoints and handlers are registered, and one existing consumer
   to copy its idempotency rule (a processed-ids table, a unique index).
2. Is Dapr already there? Look for `dapr/components/*.yaml`, `AddDaprClient`, `UseCloudEvents`,
   `WithDaprSidecar`. Is another bus (MassTransit, Wolverine) in the same service? A Dapr flow next to
   it is fine. Never send one flow over two buses, and leave the existing flows untouched.
3. Find each service's plain HTTP port (`launchSettings.json`), whether HTTPS redirection is on,
   whether a `FallbackPolicy` requires a user, and whether the gateway forwards the subscriber's route.
4. One broker, .NET only, no sidecar in production? dotnet-masstransit-messaging or
   dotnet-wolverine-messaging fits better. Microservices template: read `references/templates.md`.

Packages: `Dapr.AspNetCore` 1.19.1 (Apache-2.0, net8/9/10, brings `Dapr.Client`) in each publishing or
subscribing host. Streaming subscribers without HTTP use `Dapr.Messaging`. The AppHost needs none (Step 7).

## Step 1: one contract, shared names

```csharp
public static class ShipmentsPubSub
{
    public const string Name = "pubsub";                  // = metadata.name in the component YAML
    public const string ShipmentCancelledTopic = "shipment-cancelled";
    public const string ShipmentCancelledDeadLetterTopic = "shipment-cancelled-dead-letter";
}
public sealed record ShipmentCancelledEvent(Guid ShipmentId, string ShipmentNumber, string OrderId,
    List<CancelledProduct> Products, DateTime CancelledAt);
```

Rules:
- Put it in the publisher's contracts project; the subscriber references it. Literals in two services
  drift apart and nothing fails, the messages just go nowhere.
- Ids, business keys and what the subscriber needs to act (here the products). No emails or addresses.

## Step 2: publish after the save

```csharp
await context.SaveChangesAsync(cancellationToken);
try
{
    await daprClient.PublishEventAsync(ShipmentsPubSub.Name, ShipmentsPubSub.ShipmentCancelledTopic, evt, cancellationToken);
}
catch (DaprException ex)   // sidecar down, component missing, broker unreachable
{
    logger.LogError(ex, "Could not publish ShipmentCancelled for {ShipmentNumber}", shipment.Number);
    return ShipmentErrors.EventPublishFailed();   // 503: saved, event pending, retry is safe
}
```

Rules:
- `services.AddDaprClient()`; pass the request's token. Without a sidecar every publish throws
  `DaprException`: decide what the caller gets, never an unhandled 500, never swallowed.
- Make the request safe to repeat: if the state change is already done (shipment already cancelled),
  publish again instead of failing. The subscriber ignores duplicates.
- Save-then-publish leaves a window (saved, not published). Closing it needs an outbox, out of scope
  here. Say so in the PR.

## Step 3: subscriber host wiring

```csharp
builder.Services.AddDaprClient();
builder.Services.AddAuthentication().AddDapr();                       // reads APP_API_TOKEN
builder.Services.AddAuthorization(o => o.AddDapr("dapr-sidecar"));   // scheme "Dapr", header dapr-api-token
...
app.UseCloudEvents();        // unwraps the CloudEvent so the endpoint binds the event
app.MapSubscribeHandler();   // GET /dapr/subscribe, read once by the sidecar at startup
```

Rules:
- Without `UseCloudEvents()` the endpoint still gets called, but binds the envelope: every property
  of the event is null (measured). Validate required fields so this shows up.
- `/dapr/subscribe` stays anonymous. The subscriber route requires the sidecar policy: a user JWT
  policy gives the sidecar 401 (retried, dead-lettered); anonymous lets anyone inject events.
- `APP_API_TOKEN` must be set for both the app and daprd, or every delivery is 401. Keep `/events/...`
  routes out of the gateway.

## Step 4: subscriber endpoint and its answers

```csharp
app.MapPost("/events/shipment-cancelled", Handle)
    .WithTopic(new TopicOptions { PubsubName = ShipmentsPubSub.Name, Name = ShipmentsPubSub.ShipmentCancelledTopic,
        DeadLetterTopic = ShipmentsPubSub.ShipmentCancelledDeadLetterTopic })
    .RequireAuthorization("dapr-sidecar");
```

| Situation | Answer | Measured effect (with resiliency + dead letter topic) |
|---|---|---|
| Done, duplicate, or nothing to do | `Results.Ok()` (empty body) | acked |
| Transient (database down, race) | exception / 500, or `Ok(new { status = "RETRY" })` | retried by the policy, then dead letter |
| Poison (invalid, unknown contract) | `Ok(new { status = "DROP" })` | straight to the dead letter topic, no retries |
| 404, any reason | | same as DROP; without a dead letter topic it is gone |

Never 404 for "unknown" or "already processed", never 400/409 for a business no-op. Full matrix
without resiliency or dead letter topic: `references/failures-and-resiliency.md`.

## Step 5: an idempotent, concurrency-safe handler

```csharp
await using var tx = await db.Database.BeginTransactionAsync(ct);
var claimed = await db.ProcessedOrders
    .Where(x => x.OrderId == evt.OrderId && x.RestoredAt == null)
    .ExecuteUpdateAsync(s => s.SetProperty(x => x.RestoredAt, now), ct);   // only one delivery wins
if (claimed == 1)
{
    foreach (var p in evt.Products)
        await db.ProductStocks.Where(x => x.ProductName == p.Product)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableQuantity, x => x.AvailableQuantity + p.Quantity), ct);
}
await tx.CommitAsync(ct);
```

Rules:
- Idempotency key = a business key (order id) with a unique index, not the CloudEvent `id`: a
  republish from Step 2 gets a new `id`.
- Claim with one conditional UPDATE (or insert into a unique-keyed table) inside the same transaction
  as the effect. `AnyAsync` then `SaveChanges` lets two parallel deliveries both pass.
- Undo only what was done: if the order was never decreased, change nothing and write a marker so a
  late "created" event for that order is skipped (events on two topics have no order).
- Relative updates (`x + qty`) for quantities. Every other writer of that column needs them too.

Full handler: `examples/RestoreStock.cs`.

## Step 6: durable component, bounded retries, dead letters

Copy `examples/dapr/components/pubsub.yaml` and `resiliency.yaml` into `dapr/components/`.

Rules:
- Set `durable: "true"`, `deletedWhenUnused: "false"`, `deliveryMode: "2"`. With the defaults the queue
  was deleted when the subscriber stopped, and an event published meanwhile was lost (measured).
- Connection from `envRef` (local, Aspire) or `secretKeyRef` + `auth.secretStore` (production). A
  `secretKeyRef` without `auth.secretStore` is ignored and daprd falls back to `localhost:5672` guest.
  `guest:guest` appears only in local-only comments.
- No resiliency policy = no retries: a 500 is delivered once and lost, or dead-lettered at once.
  Bound it (`maxRetries: 5`, exponential); the default `-1` retries forever.
- Retry in one place: the resiliency policy. Not `requeueInFailure: true`, not Polly in the handler.
- Subscribe something to the dead letter topic (log + alert at least). Details: `references/components.md`.

## Step 7: run it

```bash
export PUBSUB_RABBITMQ_CONNECTION=amqp://guest:guest@localhost:5672   # local only
export APP_API_TOKEN=local-dev-token-change-me
dapr run --app-id stock-service --app-port 5152 --dapr-http-port 3501 --dapr-grpc-port 50002 \
  --resources-path ./dapr/components --scheduler-host-address "" -- dotnet run --project src/Stocks/StockService.Host --no-launch-profile --urls http://localhost:5152
```

Smoke test, other services, cleanup: `references/running.md`. Aspire: `examples/AppHost.cs` runs the same
`dapr run` per project and passes Aspire's RabbitMQ through `envRef`. CommunityToolkit.Aspire.Hosting.Dapr
13.0.0 hung or connected to the wrong broker when a component took Aspire's connection (measured).

## Step 8: tests without a sidecar

Substitute `DaprClient` (abstract) and assert the publish. POST a real CloudEvent (`application/cloudevents+json`,
event in `data`, `dapr-api-token` header): first delivery, duplicate, 5 in parallel, nothing to undo, invalid,
no token (401), and `GET /dapr/subscribe` lists topic and dead letter topic. See `references/testing.md`.

## Gotchas Claude gets wrong

1. **404 for "not found" or "already processed".** Dapr drops (or dead-letters) the message. Return 200.
2. **400/500 for a business no-op.** Retried until the policy gives up, then dead-lettered.
3. **Component with only `connectionString`.** Auto-deleted queue: events published while the subscriber is down are gone.
4. **No resiliency policy.** The first failure is dead-lettered, or with no dead letter topic, lost.
5. **`requeueInFailure: true` as the retry.** 20 redeliveries in under 5 s in a test, no limit.
6. **Forgets `UseCloudEvents()`.** No error: the handler runs with null fields.
7. **Subscriber behind JWT `RequireAuthorization` or a fallback policy.** 401 to the sidecar, or an
   empty `/dapr/subscribe` and no subscription at all. Or the opposite: anonymous and gateway-routed.
8. **App token policy without `APP_API_TOKEN` in both processes.** Every delivery is 401.
9. **Tests hit `PublishEventAsync` with no sidecar.** Every cancel returns 500 in tests.
10. **`dapr run` without `--resources-path` in slim mode.** `ERR_PUBSUB_NOT_FOUND` on every publish.
11. **`--app-port` on the HTTPS port or HTTPS redirection on.** Deliveries fail and are retried.
12. **Names as literals in two services**, or a renamed app id (new queue, old one stranded).
13. **Check-then-act idempotency** (`AnyAsync`, then save) or the CloudEvent `id` as the key.
14. **Hardcoded `amqp://guest:guest@...` or a `secretKeyRef` without `auth.secretStore`.**
15. **Retries in three places** (handler Polly, resiliency, broker requeue). They multiply.

## Files

| File | Covers |
|---|---|
| `references/components.md` | RabbitMQ fields and defaults, queue names, secrets, scopes, Redis Streams |
| `references/subscriptions.md` | `WithTopic`, `[Topic]`, declarative `Subscription`, streaming, dead letter subscriber |
| `references/failures-and-resiliency.md` | Measured answer matrix, Resiliency spec, retry layers, lost-event windows, ordering |
| `references/running.md` | `dapr run` in slim mode, smoke checks, cleanup, Aspire options and toolkit 13.0.0 results |
| `references/testing.md` | Substituting `DaprClient`, CloudEvent POSTs, the test list, Dapr.Testcontainers |
| `references/templates.md` | Paths, ports, gateway, recipe and tests for the microservices template |
| `examples/ShipmentCancelledEvent.cs` | Contract and shared pubsub/topic constants |
| `examples/CancelShipment.cs` | Publisher: save, publish, `DaprException` handling, safe repeat |
| `examples/RestoreStock.cs`, `examples/StocksData.cs` | Subscriber endpoint, answers, claim-then-update handler; `RestoredAt` marker |
| `examples/DaprPubSubSetup.cs` | `AddDaprClient`, app token auth, `UseCloudEvents`, `MapSubscribeHandler` |
| `examples/SubscriberTests.cs` | 9 xUnit tests: subscribe list, duplicate, parallel, 401, publish asserts |
| `examples/AppHost.cs` | Aspire: `dapr run` executable per project with `envRef` connection |
| `examples/dapr/components/*.yaml`, `examples/dapr/subscription-declarative.yaml` | Component, resiliency, declarative subscription |
