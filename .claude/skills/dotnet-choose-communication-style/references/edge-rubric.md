# Edge rubric

How to rule one edge sync or async, and how to defend the ruling in review.

## 1. Inventory first, rule later

List every edge before ruling any. Teams that skip the inventory find their edges one incident at a time.

| Column | Example |
|---|---|
| Caller → callee: operation | Shipments → Stocks: check stock for a new shipment |
| Same process or network | Network (separate services) |
| Calls per minute at peak | 20 |
| Payload size | 1-10 items |
| What the caller does with the result | Rejects the shipment if any item is short |
| Who owns each side | Shipments team / Stocks team |

Where edges hide in .NET code:

- **Sync, network:** Refit interfaces (`[Get]`, `[Post]`) and their `AddRefitClient<T>()` registration;
  typed clients registered with `AddHttpClient<T>()`; raw `HttpClient.GetAsync`/`PostAsJsonAsync`;
  gRPC generated `*Client` classes and `AddGrpcClient<T>()`.
- **Sync, in-process:** interfaces in a module's contracts project (often `*.PublicApi` or
  `*.Contracts`) called from another module.
- **Async:** MassTransit `IPublishEndpoint.Publish`, `ISendEndpointProvider`/`Send`, `IConsumer<T>`,
  `IRequestClient<T>` (request/reply over the broker); Wolverine `IMessageBus.PublishAsync`/`SendAsync`
  and handler classes; Azure `ServiceBusSender`/`ServiceBusProcessor`; Confluent `IProducer<,>` and
  `IConsumer<,>`; RabbitMQ.Client `BasicPublishAsync`.
- **In-process events:** a domain event dispatcher called around `SaveChangesAsync`, an
  `INotificationHandler<T>`-style handler, or a `Channel<T>` read by a hosted service.

A sync call inside a consumer is also an edge. A consumer that calls back to the producer over HTTP
makes the async edge sync again at processing time.

## 2. The callee-down test

For each edge ask: the callee is down for 10 minutes; what should the caller do? Three honest answers:

- **Fail the user's action.** The result is needed now. Creating a shipment without knowing the items
  are in stock is worse than an error message. Sync.
- **Wait and retry.** The user expects to wait a little. Rare: it holds threads and stacks latency.
  Sync with a short timeout and a bounded retry.
- **Carry on; the work can happen later.** The caller's job is done. Emailing the receiver can happen
  5 minutes later. This edge should not be a call at all. Async.

The same pair of services can give different answers for different operations. That is normal.

## 3. The four questions

1. **Is a user blocked until this completes?** Ask what the user literally cannot do next without the
   answer. A user who created a shipment is not blocked on the confirmation email or on loyalty points.
   Blocked means sync, whatever the implementation.
2. **What staleness can the consumer tolerate?** Get a number in seconds or minutes. If 60 seconds of
   lag causes no wrong decision and no support ticket, the edge is an async candidate. If the next
   action needs the write that just happened (read-your-writes), sync is usually cheaper than the
   machinery to fake freshness.
3. **How far may a failure spread?** A sync edge pushes the callee's failures into the caller's error
   rate. If the callee is less critical than the caller (notifications behind shipments, analytics
   behind checkout), a sync edge points the blast the wrong way. That alone justifies async.
4. **How different are the volumes?** If warehouse scanners post 2,000 events/s at shift change and the
   analytics consumer handles 200/s, a sync edge forces analytics to scale to the scanners' peak. A
   broker is the buffer. Read this one off your load numbers; it is the most objective question.

Order of use: Q1 and Q2 can force sync. Q3 decides most of the rest. Q4 strengthens the async case.

## 4. Availability math

Sync calls multiply availability. Two services at 99.9% chained give 99.8% at best, before the network.
Three give 99.7%. In a 30-day month that is about 43 minutes of downtime per service versus about
2 hours 10 minutes for the chain. Every sync edge you keep is a signature on that contract; keep the
ones that earn it.

## 5. Checklists

Sync when:
- The caller needs the data to continue.
- The user is waiting for the answer (a lookup, a validation, a price).
- The caller must know the result before moving on (strong consistency for this step).
- The operation is short (milliseconds to low seconds).

Async when:
- The caller doesn't need the result now; the work can run in the background.
- Several services react to the same fact.
- The flow must keep working while some services are down.
- The work is long-running (seconds to minutes).
- Traffic arrives in bursts the consumer can't absorb.

Red flags that an edge should move from sync to async:
- Cascading failures across services; timeouts are frequent.
- Retries and circuit-breaker settings keep growing to keep things stable.
- The downstream service can't keep up with the request volume.
- Services can't scale independently because they block each other.

Red flags that an edge should move from async to sync:
- Users see stale data right after their own action, and complain.
- The flow needs an immediate confirmation or validation result.
- Eventual consistency creates more edge cases in business logic than it removes.

## 6. When async is the wrong answer

Four kinds of edges should stay synchronous, permanently:

- **Read-your-writes where the next action depends on the write.** A zero staleness budget implemented
  asynchronously is a sync call with extra steps and weaker guarantees.
- **Request/reply with a tight latency need.** When the reply is the product, a broker adds hops,
  correlation IDs, reply queues and timeout handling for nothing.
- **Low-volume internal calls.** An admin operation called 40 times a day does not earn a queue, a
  consumer deployment, a DLQ, a lag alert and a runbook. The async tax is nearly fixed per edge.
- **Flows where compensation costs more than the flow.** If undoing means clawing back money or
  "unsending" emails, failing cleanly up front is simpler than an optimistic pipeline plus undo logic.

The async tax is permanent, not a migration cost: tracing across broker hops, test harnesses for
duplicates and reordering, onboarding on eventual consistency, DLQ on-call, and one more "why doesn't
it show up yet" category for support. Pay it only where an edge earns it.

Watch for prestige bias in reviews: "event-driven" sounds senior, "a plain HTTP call" sounds junior.
If every recent design concluded "events", the reviews stopped weighing the tax.

## 7. Modular monolith rules

- Default: call the other module's public API in-process. It is fast, debuggable and can share a
  transaction if the design allows it. Never call another module's tables directly.
- In-process events: dispatch after the caller's transaction commits. The handler runs in its own scope
  and its own transaction. Don't assume both writes commit together.
- Use in-process events for fan-out (one fact, several reacting modules), audit trails, and reactions
  owned by a module that changes often. Use calls for everything the caller needs an answer from.
- An in-process event held only in memory is lost on a crash or deploy. If the reaction must not be
  lost, persist it with the state change and drain it in the background: the same outbox requirement,
  at a smaller scale.
- In-process events rehearse the async rules (idempotent handlers, no reliance on order). If a module
  will be extracted later, its in-process events become broker events with little change.

## 8. Record the ruling

One row per edge. The dominant question is the part people forget; write it while it's fresh.

| Edge | Ruling | Contract | Budget | Dominant question | Justification |
|---|---|---|---|---|---|
| Shipments → Stocks: check stock | Sync | Query | p99 < 300 ms, 2 s timeout | User blocked | Creating a shipment for missing items is worse than an error |
| Shipments → Notifications: email on created | Async | Event | 5 min | Blast radius | An email outage must not stop shipments |

A year later, someone proposing to flip an edge can see which force has to have changed.

## 9. Changing a live edge

Sync to async without a big bang:

1. **Shadow:** keep the sync call. Also publish the event (through the outbox) and run the new consumer
   against a shadow store or guarded by idempotency.
2. **Parity:** define "correct" as a number before looking at data (for example 99.95% identical
   outcomes over 14 days, compared automatically). Unexplained mismatches block cutover.
3. **Cutover behind a flag:** one tenant or 5% of traffic first, watch parity and lag, then widen.
4. **Fallback window:** keep the old path dormant for one full business cycle including a peak, then
   delete the old path, the client code and the flag.

Async back to sync: list every consumer (others may have subscribed quietly), check what relies on the
stream's shape, keep the idempotency (it also protects against client retries), retire staleness
banners and support playbooks, then drain, redirect behind a flag and delete.
