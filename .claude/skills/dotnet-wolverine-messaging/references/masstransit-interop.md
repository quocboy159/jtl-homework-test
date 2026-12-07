# Moving off MassTransit one service at a time

Verified with WolverineFx 6.64.0 and MassTransit 8.5.12 on RabbitMQ 3 (Nov 2026): MassTransit to Wolverine,
Wolverine to MassTransit, and a MassTransit consumer receiving the same event next to the Wolverine one.

## How MassTransit lays out RabbitMQ

- Publishing `ShipmentService.PublicApi.ShipmentCreatedEvent` goes to a durable fanout exchange named
  `ShipmentService.PublicApi:ShipmentCreatedEvent` (namespace, colon, type name).
- Each consumer endpoint has a queue (with the kebab-case formatter and `InstanceId = "carrier-service"`:
  `shipment-created-carrier-service`), an exchange of the same name, and a binding from the message
  exchange. Faults go to `<queue>_error`, skipped messages to `<queue>_skipped`.
- The body is MassTransit's JSON envelope (`messageType: ["urn:message:Namespace:TypeName"]`, `message: {...}`),
  content type `application/vnd.masstransit+json`.

## Receiving from MassTransit

```csharp
opts.ListenToRabbitQueue("stock-service.shipment-created",
        q => q.BindExchange("ShipmentService.PublicApi:ShipmentCreatedEvent"))
    .DefaultIncomingMessage<ShipmentCreatedEvent>()
    .UseMassTransitInterop()
    .ProcessInline()
    .DeadLetterQueueing(new DeadLetterQueue("stock-service.shipment-created.errors"));
```

- `DefaultIncomingMessage<T>()` is required. Wolverine can't read the message type from MassTransit
  metadata on RabbitMQ (docs, and measured: without it every message is dead-lettered with "The envelope
  has no Message or MessageType name"). So one interop queue carries one message type.
- `UseMassTransitInterop()` unwraps the envelope. Its callback customizes the inner JSON serializer
  (`mt => ...`) and can map a tenant id from MassTransit headers.
- The MassTransit publisher must keep its default envelope serializer. `UseRawJsonSerializer()` on the
  MassTransit side breaks this setup.
- Reference the same contract assembly (the publisher's PublicApi). The CLR type must deserialize from
  the same JSON; property names and casing must match.
- Use a new queue name. Measured: binding the Wolverine listener to the old MassTransit queue fails with
  `PRECONDITION_FAILED - inequivalent arg 'x-dead-letter-exchange'`, the host still starts and the listener
  stays without a consumer.
- If you must keep the old queue (no drain step): `DeadLetterQueueing(new DeadLetterQueue("<new error queue>",
  DeadLetterQueueMode.InteropFriendly))` on that listener. Measured: Wolverine then declares the old queue
  without the dead letter argument, consumes from it, and moves failures itself, with `exception-type`,
  `exception-message` and `original-destination` headers. The error queue must be a name MassTransit never
  created: reusing an existing `<queue>_error` failed the same way. Tests against fresh containers can't
  show either failure; test against a broker that has the old topology.

## Publishing to MassTransit consumers

```csharp
opts.PublishMessage<StockDecreasedEvent>()
    .ToRabbitExchange("StockService.PublicApi:StockDecreasedEvent")
    .UseMassTransitInterop();
```

- Publish to the exchange MassTransit consumers bind to: `<Namespace>:<TypeName>` of the contract.
  Measured: a MassTransit 8 consumer of `StockDecreasedEvent` received the message published this way.
- Keep that exchange for MassTransit traffic only (docs). Wolverine-to-Wolverine messages get their own.
- See `examples/PublishToMassTransit.cs`.

## Cut-over checklist for one consumer service

1. Add the Wolverine packages (`WolverineFx.RabbitMQ`, `WolverineFx.RuntimeCompilation`) to the service.
2. Write the Wolverine handler next to the old consumer; both call the same use case.
3. Register Wolverine with the interop listener above. Remove `AddMassTransit`, the consumer class and
   the MassTransit package references from the service. Shared projects that reference MassTransit only for
   a constant (a trace source name) may stay; no bus may be registered.
4. Keep the idempotency marker (business key + unique index). During the cut-over the same event can be
   handled twice: once from the old queue by an old instance, once from the new queue.
5. Update tests: publish with a MassTransit bus in the test project, wait with a tracked session.
6. Deploy. From the first start, the new queue is bound and gets every new event. The old queue still
   gets a copy too, because it is still bound to the same exchange.
7. When no old instance is running: move what is left in the old queue to the new one (management UI
   "Move messages" or a shovel). Duplicates are harmless after step 4.
8. Inspect `<old queue>_error`, then delete the old queue, its `_error` and `_skipped` queues and its exchange.
   A bound queue nobody reads grows forever and eventually triggers broker memory alarms.
9. Update `AGENTS.md` / README: which services use which bus, and the new queue names.

## Tracing across the boundary

Measured: with `AddSource("Wolverine")` and MassTransit's source both enabled, the Wolverine `receive`
span (kind Consumer) has the MassTransit `send` span as its parent, in the same trace. The MassTransit
consumer in the other service is a sibling under the same `send` span.

## When the publisher moves too

Move consumers first, publishers last. When the publisher moves to Wolverine, keep publishing to the
same `<Namespace>:<TypeName>` exchange with `UseMassTransitInterop()` until the last MassTransit consumer
is gone; then switch to plain Wolverine routing and drop the interop.
