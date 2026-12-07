# Contracts, publish vs send, endpoint names, Azure Service Bus

Checked with MassTransit.RabbitMQ 8.5.12 against a RabbitMQ 3.13 container (Nov 12, 2026): queue and
exchange names below were listed with `rabbitmqctl` after the bus started.

## Contracts

```csharp
namespace StockService.PublicApi;   // the publisher's PublicApi project

public sealed record StockReservationFailedEvent(string OrderId, IReadOnlyList<StockReservationFailure> Failures, DateTime FailedAt);
public sealed record StockReservationFailure(string Product, string ErrorCode);
```

- The publisher owns the contract. Consumers add a project reference to the publisher's PublicApi (or a
  shared contracts package). Never copy the record into the consumer service.
- Message identity is the full type name. On RabbitMQ the publish exchange is literally
  `StockService.PublicApi:StockReservationFailedEvent`. A copy in another namespace binds to another
  exchange: nothing arrives and nothing fails.
- Events: past tense (`StockReservationFailed`, `ShipmentCancelled`). Commands: imperative
  (`ReserveStock`, `CancelShipment`).
- Carry ids, codes and the data every consumer needs. No emails, phone numbers, addresses or tokens: the
  message sits in queues, `_error` queues and logs. A consumer that needs personal data reads it from
  its own store or asks the owner.
- Error codes, not messages: `"Stocks.InsufficientStocks"`, the same codes the HTTP API returns.
- Evolve by adding optional properties. The default serializer (System.Text.Json) leaves missing
  properties at their default and ignores unknown ones. Renaming or removing a property, or changing
  its type, is a new contract (`...V2`) published side by side until every consumer moved.
- Don't put behavior, EF entities or domain types in contracts. Map at the edges.

## Publish vs send

| | Publish (event) | Send (command) |
|---|---|---|
| Who receives | Every queue bound to the type: zero, one or many services | One queue you name |
| API | `IPublishEndpoint.Publish`, `context.Publish` in a consumer | `ISendEndpointProvider.GetSendEndpoint(new Uri("queue:reserve-stock"))`, then `Send` |
| Coupling | Publisher doesn't know the consumers | Sender knows the receiver's queue |

```csharp
var endpoint = await sendEndpointProvider.GetSendEndpoint(new Uri("queue:reserve-stock"));
await endpoint.Send(new ReserveStock(orderId, items), cancellationToken);
```

Rules:
- Default to publish for "something happened". Send only when exactly one service must act.
- No `EndpointConvention.Map<T>(...)`: it is global static state, hides the destination and breaks
  test isolation. Name the queue at the call site or in one constant.
- Inside a consumer, publish and send through `context` (`context.Publish`, `context.Send`). The
  message keeps the `ConversationId` and `InitiatorId`, so the trace and the logs connect.
- Outside a consumer (an HTTP handler): write, `SaveChanges`, then publish. If the process dies between
  the two, the event is lost; the transactional outbox closes that gap and is out of scope for this
  skill. Never publish before `SaveChanges` without a bus outbox: the event goes out even when the save
  then fails.
- A consumer can close the gap for its own output: record the outcome, and on a duplicate re-publish the
  result event instead of doing nothing (see `examples/IdempotentDecrease.cs`).

## Endpoint names

`SetKebabCaseEndpointNameFormatter()` names a consumer's queue after the class without `Consumer`:
`ShipmentCreatedConsumer` -> `shipment-created`. Two services that both have a `ShipmentCreatedConsumer`
then read from the same queue as competing consumers: each event reaches one of them.

| Option | Queue name (measured) | Use when |
|---|---|---|
| `.Endpoint(e => e.InstanceId = "stock-service")` | `shipment-created-stock-service` | The repo already does this, or per consumer control |
| `new KebabCaseEndpointNameFormatter("stocks", false)` with `SetEndpointNameFormatter` | `stocks-shipment-created` | One prefix for every consumer in the service |
| `ConsumerDefinition<T>` with `EndpointName = "stocks-shipment-created"` | as given | Definitions already hold retry and concurrency settings |

Rules:
- One queue per service per consumer. Instances of the same service share it (competing consumers is
  what you want there). Never use a per-instance name (machine name, random id): every replica then
  handles every message.
- `ConfigureEndpoints(context)` creates the queue, a fanout exchange with the queue's name, and binds
  it to the message type exchange. Renaming the queue or removing the consumer leaves the old queue and
  binding behind. Delete them in the broker, or messages pile up unread (or in `<queue>_skipped`
  when the queue still exists but no consumer handles the type).
- `_error` and `_skipped` queues appear on first use, not at startup.

## Concurrency and ordering

```csharp
bus.AddConsumer<ShipmentCreatedConsumer>()
    .Endpoint(e => { e.InstanceId = "stock-service"; e.ConcurrentMessageLimit = 8; e.PrefetchCount = 16; });
```

- Each service consumes several messages at once by default. Two copies of the same message can run at
  the same time: idempotency needs a unique index, not a check.
- Order is not guaranteed once there is concurrency, retry or more than one instance. If one entity's
  messages must be applied in order, carry a version or timestamp and ignore older ones; a
  `ConcurrentMessageLimit = 1` endpoint only orders within one instance.

## Azure Service Bus (short)

```csharp
bus.UsingAzureServiceBus((context, cfg) =>
{
    cfg.Host(connectionString);
    cfg.ConfigureEndpoints(context);
});
```

- Package `MassTransit.Azure.ServiceBus.Core`, same `[8.5.12,9.0.0)` range. Consumers, contracts and
  endpoint names don't change.
- Publish uses a topic per message type; each receive endpoint is a queue with a subscription that
  forwards to it. Topics need the Standard tier or higher; Basic has queues only.
- Faulted messages still go to `<queue>_error` by default. To use the native dead-letter queue instead,
  call `ConfigureDeadLetterQueueErrorTransport()` (and `ConfigureDeadLetterQueueDeadLetterTransport()`
  for skipped messages) on the receive endpoint. Pick one place and give it an owner.
- Azure name limits: queue and topic paths up to 260 characters, subscription names up to 50. Long
  namespaces in message types and long endpoint names hit the subscription limit first.
- Retry, idempotency and the gotchas in SKILL.md are the same.
