---
name: dotnet-choose-communication-style
description: >
  Choose how .NET modules and services talk, edge by edge: in-process call or event, sync HTTP
  (typed HttpClient, Refit) or gRPC, or async queue commands, pub/sub events and event streams
  (RabbitMQ, Azure Service Bus, Kafka; MassTransit or Wolverine). Interviews first, rules each edge
  (is a user blocked, staleness budget, blast radius, volume mismatch), picks command, event or query
  contracts, thin or fat payloads, orchestration or choreography, flags save-then-publish dual writes,
  requires an outbox and idempotent consumers on every async edge, and writes an ADR to
  docs/adr/NNNN-<slug>.md.
  USE FOR: "sync or async between services", "HTTP or messaging", "should this be an event", "do we
  need RabbitMQ", "Kafka or RabbitMQ", "saga or orchestration", "how should our services communicate".
  DO NOT USE FOR: client-facing API style (use dotnet-choose-api-style), splitting into services
  (dotnet-choose-architecture), retries and circuit breakers (dotnet-add-resilience), or writing
  broker, consumer and outbox code.
---

# Choose Sync or Async, Edge by Edge

Agents pick one style for the whole system: "we're event-driven" or "HTTP is simpler". Both fail.
Sync everywhere lets the least critical service take down the most critical one. Async everywhere pays
the eventual-consistency tax on lookups that were natural request/reply. This skill rules each edge
with a reason, a number and an owner, checks every async edge's reliability baseline, and records it
all in an ADR. It writes no code.

Decision skill, no compiled examples. The flow was A/B tested on a copy of the microservices template
layout (Shipments, Stocks and Carriers services, Refit over HTTP, MassTransit 8 on RabbitMQ).

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`, the solution layout and `docs/adr/` (numbering, earlier decisions).
2. Inventory the edges from code before ruling anything: caller, callee, operation, calls per minute at
   peak, and what the caller does with the result.

| Look for | Edge type |
|---|---|
| Refit interfaces (`[Get]`, `[Post]`), typed `HttpClient`, `AddHttpClient<T>`, gRPC `*Client` classes | Sync, between services |
| A module's public API interface called from another module | Sync, in-process |
| `IPublishEndpoint.Publish`, `Send`, `IConsumer<T>` (MassTransit); `IMessageBus` (Wolverine); `ServiceBusSender`, `IProducer<TKey, TValue>` | Async |
| Domain events dispatched in-process after `SaveChangesAsync` | In-process event |

3. Hunt for dual writes: a handler that saves (`SaveChangesAsync`, `InsertOneAsync`, `CommitAsync`)
   and then calls `Publish`/`Send`/`SendMessageAsync`/`ProduceAsync`, with no outbox registered
   (MassTransit `AddEntityFrameworkOutbox` or `AddMongoDbOutbox`, a Wolverine durable outbox, or an
   outbox table plus relay). Write down each one by file and line.
4. For each consumer: does it dedupe with a unique key inside its own transaction? Does it log a
   business failure and acknowledge, so the workflow stalls silently?
5. State what already runs (broker, library, tracing, DLQ alerts, on-call) and what switching costs.

Simpler answers first: same process (monolith, modular monolith) → call the module's public API
in-process, no broker. One consumer, low volume, inside one service → a background job.

## Interview: one message, no recommendation

```text
Before I recommend anything, I need these answers (one line each is fine):
1. Edges: caller, callee, why, calls/min at peak, what the caller does with the result. Same process?
                                                  -> in-process vs network changes every default
2. Per edge: is a user blocked until it completes? What can't they do next without the answer?
                                                  -> blocked needs sync; "waiting for an email" is not blocked
3. How stale may the consumer's data be (seconds, minutes)? Must anyone see their own write at once?
                                                  -> sets the staleness budget; read-your-writes pulls to sync
4. If the callee is down for 10 minutes: fail, wait and retry, or carry on?  -> "carry on" = not a call
5. Do producer and consumer run at very different volumes or in bursts?  -> a broker buffers a mismatch
6. How many consumers react to the same fact, now and soon?  -> one: call or command; many: event
7. Must it commit atomically with the caller's write (money, stock)? Compensation cost?  -> costly = sync
8. What do you run already: broker, outbox/inbox, tracing, DLQ alerts, on-call?  -> the async tax per edge
```

Ask in one batch; don't recommend before the answers. Non-interactive run or "just pick": list the
questions anyway, answer each with an explicit assumption (from the code where possible), continue,
and write the ADR as `Proposed` with "Assumptions to confirm". `Accepted` only after the user confirms.

## Rule every edge

Run the callee-down test first ("Stocks is down for 10 minutes: fail, wait, or carry on?"), then the
four questions. One ruling per edge, not per service pair.

| Question | Points to sync when | Points to async when |
|---|---|---|
| Is a user blocked? | The next action needs the answer | The user only waits for a side effect |
| Staleness budget | Must read own write (budget zero) | Seconds to minutes are fine (a number, not "real-time") |
| Blast radius | Carrying on without the callee would be wrong | The callee is less critical than the caller |
| Volume | Similar rates, low volume | Bursts the consumer can't absorb |

| Option | Caller waits | Availability coupling | Consistency | Standing cost | Use when |
|---|---|---|---|---|---|
| In-process call (module public API) | Yes | None (same process) | Transaction | Lowest | Default inside a modular monolith |
| In-process event | No | None | After commit, not the same tx | Low | Fan-out, audit, reactions that change often |
| Sync HTTP (REST, Refit) | Yes | Multiplies (99.9% x 99.9% = 99.8%) | Strong per call | Timeouts, retries, breaker | User waiting, query or lookup |
| Sync gRPC | Yes | Multiplies | Strong per call | Proto contracts, HTTP/2 | Internal, high throughput, streaming |
| Async command (queue, one consumer) | No | Broker absorbs outage | Eventual | Broker, DLQ, idempotency | Background task, load leveling |
| Async event (pub/sub) | No | Broker absorbs outage | Eventual | Schema versioning, tracing | Many consumers react to one fact |
| Event stream (log) | No | Broker absorbs outage | Eventual, replayable | Highest ops | Replay, very high volume, per-key order |

Record each ruling with its dominant question and a number: latency bound and timeout for sync,
staleness budget for async. A matrix where every edge went the same way was defaulted, not decided.
Checklists, red flags and when async is wrong: `references/edge-rubric.md`.

## Default and when it flips

- Default: synchronous at the user-facing boundary, asynchronous behind it, decided per call.
- Modular monolith: in-process calls; in-process events only for fan-out, audit, often-changing reactions.
- Between services: the default flips from "call it" to "prove it must be a call", not to "async".
- Sync flips to async when the callee is less critical than the caller, volumes mismatch, several
  consumers react, or you see cascading failures, frequent timeouts and growing retry config.
- Async flips to sync when the next action depends on the write, request/reply latency is tight, the
  edge is low-volume (the async tax is per edge), or compensation would cost more than the flow.

## Pick the contract and the payload

- Event: the sender would work the same with zero consumers. The producer owns the schema.
- Command: one team directs an outcome in another and cares about the result. One hop, never a chain.
- Query: removing it only breaks a read. Queries are coupling too; count them.
- Payload: IDs, the fact, and the fields consumers need at event time. PII and whole entities stay out
  by default. A thin event whose consumers call back is async delivery with sync processing.
- Workflow: orchestration if one team can own the outcome end to end; otherwise choreography plus a
  watchdog that alerts on stalls. Name who gets paged. Details: `references/contracts-and-workflows.md`.

## Every async edge: requirements, not options

| Requirement | Proof | If missing |
|---|---|---|
| Outbox: state change and message commit in one transaction | No save-then-publish in any handler | A crash between the two loses the event, silently |
| Idempotent consumer | A test delivers the same message twice; state changes once | Double points, double emails, double stock decrease |
| DLQ with an owner | Alert on DLQ depth, runbook, replay path | Poison messages sit unseen |
| Staleness budget with a lag alert | End-to-end lag metric against the number | "Eventually" becomes "never" unnoticed |
| Failure-mode table | Duplicate, reorder, loss, poison, lag rows with budgets | The design covers only the happy path |

Rules:
- Flag every save-then-publish dual write you found, by file, as a gap in the ADR. State the risk in
  business terms ("a shipment with no carrier booking and no error anywhere").
- Don't write outbox, inbox or consumer code. Record the requirement; implementation is a later task.
- "The broker guarantees exactly-once" is not proof. Ask for the delivered-twice test. Details and
  the failure-mode table: `references/reliability-baseline.md`.

## Broker and library

- One backbone unless a documented budget needs a second. Keep the broker the team already runs.
- Don't push a broker. RabbitMQ is a common self-hosted default, Azure Service Bus on Azure, SQS/SNS on
  AWS. Kafka or Event Hubs only for replay, very high volume or per-key ordering; not for a work queue.
- Library: keep what the repo uses. MassTransit v8 is open source; v9 and later are commercial
  (checked Nov 2026). Wolverine and the raw SDKs are the alternatives. No recommendation either way.
- Sync edges need timeouts and a circuit breaker (dotnet-add-resilience, December pack). They reduce
  the impact of sync coupling; they don't remove it. Details: `references/transports.md`.

## Write the ADR

Path `docs/adr/NNNN-<slug>.md`: next free 4-digit number, create the folder if missing. Template:
`references/adr-template.md`. Sample: `examples/0001-shipment-service-edges.md`.

```markdown
# NNNN. <Decision as a statement>
**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD
## Context             facts with numbers, edges found in code, gaps (dual writes), assumptions to confirm
## Options considered  decision table + 1-2 lines per option
## Decision            edge matrix: edge | ruling | contract | transport | budget | dominant question | owner
## Consequences        Positive / Negative (including the async tax and the requirements it creates)
## Revisit when        measurable triggers + a review date
```

## Hand off and stop

No projects, packages, consumers, outbox tables or code edits: the ADR is the deliverable. Next: your
normal workflow (or dotnet-add-feature) for the edges, dotnet-add-resilience (December pack) for HTTP,
dotnet-write-integration-tests for delivered-twice tests, dotnet-choose-api-style for client-facing
style, dotnet-choose-architecture for a service split.

## Gotchas Claude gets wrong

1. **"We're event-driven"** rebuilds lookups as request/reply over a broker. A waiting user gets HTTP.
2. **Every in-process call becomes HTTP after extracting a service.** That chains availability.
3. **`SaveChangesAsync` then `Publish` is a dual write.** A crash between them loses the event;
   publishing first sends an event for data that never committed. Flag it; require an outbox.
4. **Exactly-once is assumed.** Brokers deliver at least once. Prove idempotency with a test.
5. **Check-then-insert dedup** (`AnyAsync`, then `Add`) races without a unique index on the key.
6. **Money effects dedupe on the message id only.** A producer retry has a new id; use ShipmentId.
7. **A sync stock check plus an async decrement is not a reservation.** Two orders pass the same
   check. Reserve in one sync command, or accept the window and design the compensation.
8. **A consumer logs a business failure and acknowledges.** Nobody is paged. Publish a failure event.
9. **Command chains A → B → C dressed up as messaging**: a distributed call stack nobody owns.
10. **PII and whole entities in events.** They land in broker retention, logs and every consumer's DB.
11. **Thin events with sync callbacks.** Carry what consumers need, or let them keep a local copy.
12. **Choreography with no owner or watchdog.** A stalled workflow pages nobody.
13. **"Real-time" accepted as a requirement.** Ask for a staleness number and a lag alert.
14. **Kafka for a work queue "for scale"**, or each team picking its own broker.
15. **Retries and breakers as the fix for sync coupling.** They cut impact only; a retried POST can apply twice.
16. **Rules per service pair instead of per edge.** One pair can have a sync query and an async event.

## Files

| File | Covers |
|---|---|
| `references/edge-rubric.md` | Edge inventory, callee-down test, 4 questions, availability math, checklists, red flags, when async is wrong, modular monolith rules, changing a live edge |
| `references/contracts-and-workflows.md` | Command, event or query; versioning; thin vs fat payloads; orchestration vs choreography; compensation; request/reply over a broker |
| `references/reliability-baseline.md` | Dual writes and the outbox requirement, idempotent consumers, the delivered-twice test, 5 failure classes with budgets, DLQ, ordering, staleness budgets |
| `references/transports.md` | In-process calls and events, HTTP with Refit and resilience, gRPC, broker comparison, one backbone, MassTransit/Wolverine/raw SDKs, tracing |
| `references/adr-template.md` | ADR sections with the edge matrix and failure budgets |
| `examples/0001-shipment-service-edges.md` | Sample ADR: stock check stays sync, notifications/loyalty/analytics as events, dual write flagged |
