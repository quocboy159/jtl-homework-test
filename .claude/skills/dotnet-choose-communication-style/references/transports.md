# Transports and libraries

Pick the transport after the ruling, not before. Keep what the repo already runs unless a documented
budget can't be met with it.

## In-process (monolith, modular monolith)

- **Module public API:** an interface in the module's contracts project, implemented inside the module
  and registered in DI. The caller references only the contracts project. Cost: a method call. It can
  share a transaction if both modules write the same database and the design allows it.
- **In-process events:** raised by the domain, dispatched after `SaveChangesAsync` commits, handled in
  a new scope. An in-memory dispatch (`Channel<T>`, a list drained by a hosted service) loses events on
  a crash or deploy. If the reaction must not be lost, persist the event with the state change and
  drain it in the background.
- No broker is needed for any of this. Add one when a module is extracted, not before.

## HTTP

- Typed `HttpClient` (`AddHttpClient<T>()`) or Refit (`AddRefitClient<T>()`). Base address from
  configuration or service discovery, never hard-coded.
- `Microsoft.Extensions.Http.Resilience` with `AddStandardResilienceHandler()` adds a concurrency
  limiter, a total request timeout, retries with backoff, a circuit breaker and a per-attempt timeout.
  Aspire's ServiceDefaults turn it on for every client.
- The standard handler retries every HTTP method by default. For a POST that changes state, disable
  retries for unsafe methods (`options.Retry.DisableForUnsafeHttpMethods()`) or send an idempotency
  key the callee honors. Otherwise a timeout plus retry can apply the operation twice.
- Set the total timeout below the caller's own budget, and pass the `CancellationToken` through.
- Decide the fallback per edge: fail the request, serve a cached value, or degrade the response.
- Retries and breakers reduce the impact of sync coupling. They don't remove it. If an edge needs more
  and more of them, revisit the ruling. Setup details: dotnet-add-resilience (December pack).

## gRPC

- Internal service-to-service calls with strict latency or throughput needs, strongly typed `.proto`
  contracts, and streaming (server, client, bidirectional).
- Runs on HTTP/2. Browsers need gRPC-Web. Payloads are binary, so ad-hoc debugging is harder than JSON.
- Set a deadline on every call; the default is none.
- It changes the wire format, not the ruling: a gRPC call is still a sync edge with multiplied
  availability. Choosing between REST and gRPC: dotnet-choose-api-style.

## Brokers

| Broker | Shape | Replay | Ordering | Operations | Good for |
|---|---|---|---|---|---|
| RabbitMQ | Queues, exchanges, routing | No (messages leave on ack); streams add a log | Per queue, lost with competing consumers | Self-hosted or a hosted offering | Commands, pub/sub, flexible routing; a common self-hosted default |
| Azure Service Bus | Queues and topics with subscriptions | No | Sessions give per-key order | Managed | Teams on Azure; built-in DLQ, scheduled and deferred messages |
| Amazon SQS + SNS | Queues + fan-out topics | No | FIFO queues per message group | Managed | Teams on AWS |
| Apache Kafka | Partitioned log | Yes, by retention | Per partition key | Highest (or a managed service) | Replay, very high volume, per-key order, stream processing |
| Azure Event Hubs | Partitioned log (Kafka-compatible endpoint) | Yes, by retention | Per partition key | Managed | Kafka-style needs on Azure |

Three questions settle most choices:
- Need to replay history? A log (Kafka, Event Hubs).
- Need rich routing rules? RabbitMQ.
- Want zero broker operations inside one cloud? Azure Service Bus or SQS/SNS.

Rules:
- **One backbone.** Every broker means its own monitoring, upgrades, failure drills, client setup,
  outbox and dedup tooling, and one more set of delivery semantics in every engineer's head. A second
  broker needs a written budget the first one can't meet, and the team asking for it operates it.
- **Judge against your failure budgets,** not benchmark charts: per-message ack, delayed redelivery,
  DLQ behavior, ordering scope, replay.
- **The backbone is shared-fate infrastructure.** An outage degrades every async flow at once. Name the
  team that owns its availability and fund real HA.
- **Managed changes the operating cost, not the decision.** The vendor's limits (throughput, message
  size, retention) become your constraints.
- **Kafka is not a faster queue.** For a work queue with per-message ack, retries and DLQ, a queue
  broker fits better. "We might need Kafka scale someday" is not a budget.
- Broker semantics leak into code (ordering, redelivery, consumer groups). Switching later means
  re-checking every edge's budgets: a long project. Record the choice in the ADR.

## Libraries

| Option | What it gives | Note |
|---|---|---|
| MassTransit | One API over RabbitMQ, Azure Service Bus, SQS and Kafka; retries, error queues, sagas, transactional outbox, request client | v8 is open source; v9 and later are commercial (checked Nov 2026) |
| Wolverine | Messaging plus local handlers; RabbitMQ, Azure Service Bus, SQS, Kafka; durable outbox and inbox; sagas | Check its current license and version before adopting |
| Raw SDKs (`RabbitMQ.Client`, `Azure.Messaging.ServiceBus`, `Confluent.Kafka`) | Full control, fewest dependencies | You build retries, DLQ handling, outbox, dedup and tracing yourself |

Rules:
- Keep the library the repo uses. Switching library is its own decision with its own ADR.
- This skill makes no library recommendation. Licensing and support lines change; check them at the
  time of the decision and date the note.
- Don't mix libraries on one backbone without a reason. Message envelopes and headers differ.

## Tracing across hops

Async debugging without distributed tracing is guesswork. Trace context must travel in message headers
from publisher to consumer. MassTransit and Wolverine emit OpenTelemetry activities; raw SDKs need the
propagation set up by hand. Setup: dotnet-opentelemetry-observability or dotnet-aspire-observability
(December pack).
