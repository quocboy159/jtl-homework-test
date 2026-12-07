# Contracts and workflows

After an edge is ruled sync or async, it still needs a contract type, a payload shape and, for
multi-step flows, an owner.

## Command, event or query

The real question is who knows about whom.

| Contract | Says | Dependency | Who owns the schema | Typical transport |
|---|---|---|---|---|
| Command | "Do this" | Sender knows the receiver and cares about the outcome | Receiver | Queue (one consumer), or a sync call |
| Event | "This happened" | Consumers depend on the producer's fact; producer doesn't know them | Producer | Pub/sub topic or stream |
| Query | "Tell me" | Caller depends on the receiver's data shape and availability at read time | Receiver | Sync call |

Heuristic under pressure:
- If the sender would work the same with zero consumers, it's an **event**.
- If you can't name the team accountable for the outcome, it can't be a **command**: nobody is directing.
- If removing the edge only breaks a read path, it's a **query**.

How the wrong choice moves ownership: Shipments creates a shipment. Modeled as commands, Shipments sends
`BookCarrier`, `DecreaseStock`, `SendShipmentEmail`, `GrantLoyaltyPoints` and `TrackShipment`. Now the
Shipments team must know every downstream reaction, and every new reaction is a change on its backlog.
Modeled as one event, Shipments publishes `ShipmentCreated` and owns one thing: the fact and its schema.
Carriers, Stocks, Notifications, Loyalty and Analytics each own their reaction. A new consumer needs
zero changes in Shipments.

Expect a first pass to be command-heavy: that's call-stack thinking surviving in message form.
Challenge each command: is anyone directing an outcome, or is a service announcing a fact?

**Command chains are distributed call stacks.** A commands B, B commands C, C commands D. No step can
see the others, every schema change ripples down the chain, and when C fails nobody owns the
half-finished flow. Keep commands as single deliberate hops where one team wants a specific outcome.

## Naming and versioning

- Events: past tense, in the producer's language (`ShipmentCreated`, `ShipmentDelivered`).
  Commands: imperative (`ReserveStock`, `BookCarrier`). Queries: a question (`GetStockLevels`).
- Every event carries an `EventId`, `OccurredAt`, the aggregate id (ShipmentId), and a version or
  sequence number per aggregate so consumers can detect out-of-order delivery.
- Contracts live in a contracts project owned by the producer (in the microservices template layout,
  the producing service's `*.PublicApi` project).
- Additive changes only: add optional fields. Removing, renaming or retyping a field, or adding a
  required one, is a new version (`ShipmentCreatedV2`, or a `schemaVersion` field) with a period
  where both are published.
- A queue moves coupling from a URL to a schema. Plan versioning on day one.

## Thin, fat or in between

| Shape | Carries | Who pays | Hidden cost |
|---|---|---|---|
| Thin | Id + fact | Consumers and the producer's read path | Callback storms (one write becomes N reads); producer down stalls consumers |
| Fat | The state consumers need | The producer, forever | Every field is a contract; PII copied everywhere; heavy replays |
| Thin-plus (default) | Ids, the fact, status, time, version, plus fields every consumer needs at event time | Shared | Needs a consumer-needs table up front |

Decide per event, with four inputs:
- **Consumers and their needs.** List actual consumers and the fields each needs. One consumer needing
  three fields: fat is cheap. Many consumers needing different slices: carry the shared core.
- **Staleness.** Consumers acting on state at event time are fine with embedded data. Consumers that
  need current state must read the source anyway; embedded data is decoration for them.
- **PII and compliance.** Personal data defaults out of the payload. An event log is effectively
  immutable and copied into every consumer's storage and logs; deleting a person from it later is
  close to impossible. Carry the id; let authorized consumers read through an audited API.
- **Replay and retention.** If the topic is replayed to bootstrap new consumers, every byte and every
  sensitive field multiplies.

**Local copies beat callbacks.** A consumer that needs a field from an earlier event stores it.
Notifications keeps the receiver's email from `ShipmentCreated`, keyed by ShipmentId, so
`ShipmentStatusChanged` can stay thin (ShipmentId, OrderId, Status, OccurredAt, Version) without a
callback. Analytics drops personal fields on ingest.

**Thin event + sync callback = sync processing.** Delivery is async, but the consumer can't finish
without the producer being up. That brings back the coupling the async ruling removed.

## Orchestration or choreography

Decided by one question: which team gets paged when the whole workflow stalls?

Step ownership is not workflow ownership. Carriers owns booking, Stocks owns the decrease,
Notifications owns emails. Who owns "an order placed at 9:00 is shipped, stock is decreased and the
customer is told by 12:00"? Every step can be green while the flow between them is broken: events
published and never consumed, a shipment stuck between states for six hours.

Decision procedure, per flow:
1. Name the outcome and its business cost per hour of stall.
2. If one team can own it end to end (visibility into every step, standing to demand changes), use an
   orchestrator that team runs: a saga or process manager (MassTransit and Wolverine both have sagas;
   a state table plus a handler also works). Flow state is visible in one place.
3. If no team can own it, choreography plus a **watchdog** is the floor: a component that consumes
   every event of the flow, times the gaps between steps and pages the owner of the step where it
   stalled.
4. Decide per flow, not per system. Orchestrate the core flow; let notifications, loyalty and analytics
   stay choreographed off its events. Hybrid is the norm.

If nobody can say who is paged for a stalled flow, write that down in the ADR: assign an owner, fund
the watchdog, or accept the risk explicitly.

## Compensation

- A saga replaces a distributed transaction with local transactions plus compensating actions. Each
  compensation is itself an async edge with the full reliability baseline.
- If the compensation graph is bigger than the flow (money moved and clawed back, emails sent that
  can't be unsent), keep the step sync and fail up front.
- A business rejection downstream (Stocks can't decrease because the last units went to another order)
  must become an explicit signal: a failure event (`StockDecreaseRejected`) the owner reacts to, not a
  log line.

## Request/reply over a broker

Possible (correlation id plus a reply queue; MassTransit `IRequestClient<T>`). Use it only when the
broker's buffering is the point: bursty load, a callee that may lag, no user waiting. If a user is
waiting for the reply, use HTTP or gRPC.
