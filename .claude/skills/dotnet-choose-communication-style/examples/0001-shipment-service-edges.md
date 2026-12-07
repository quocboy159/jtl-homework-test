# 0001. Stock check stays synchronous; notifications, loyalty and analytics react to events through an outbox

**Status:** Proposed
**Date:** 2026-11-11

## Context

- Services today: Shipments, Stocks and Carriers, each with its own database, behind a gateway.
- Edges found in code:
  - `CreateShipment.Handler.cs` calls Stocks `POST /api/stocks/check` over HTTP (Refit client
    `IStockServiceApi`, standard resilience handler), saves the shipment, then publishes
    `ShipmentCreated` with MassTransit 8 on RabbitMQ.
  - Carriers consumes `ShipmentCreated` and books the carrier.
  - Stocks consumes `ShipmentCreated` and decreases stock, deduping on `OrderId` in a
    processed-orders table.
- Coming next: Notifications (email on created and on every status change), Loyalty (points per
  shipment), Analytics (dashboards).
- One teammate proposes making everything async, including the stock check. Another proposes plain
  HTTP everywhere.
- Gaps found in code:
  1. **Dual write.** `CreateShipment.Handler.cs` calls `SaveChangesAsync` and then
     `publishEndpoint.Publish(...)` with no outbox registered. If the process stops between the two,
     the shipment exists with no carrier booking and no stock decrease, and nothing logs an error.
     Adding Loyalty would add "no points" to that list.
  2. **The check is not a reservation.** Stock is checked synchronously but decreased later by an
     event. Two shipments for the last units can both pass the check. When the decrease is then
     rejected, the Stocks consumer logs a warning and acknowledges; Shipments never hears about it.
  3. **PII in events.** `ShipmentCreated` carries the receiver email and address to every consumer.
     Carriers needs the address; Analytics and Loyalty need neither.
  4. **Unknown carrier dropped in Carriers.** The Carriers consumer dedups on `OrderId` (a lookup, then
     an insert backed by a unique index; a duplicate counts as done). But an unknown carrier is logged and
     acknowledged, like gap 2: the shipment never gets a carrier and nobody is told.

### Assumptions to confirm

- Peak 20 shipments per minute, about 3,000 per day, about 4 status changes per shipment. Not in the
  repo; typical for the domain.
- Users must see a stock error when creating a shipment (the endpoint returns it today).
- Emails may arrive up to 5 minutes late; dashboards may be 15 minutes stale.
- Points are granted when a shipment is delivered, not created, so cancelled shipments never earn
  points and need no clawback.
- RabbitMQ stays the only broker; the team already runs it. Tracing goes through OpenTelemetry.
- No DLQ alerts exist today; each consuming team will own its error queue.

## Options considered

| Option | User-facing latency | Availability of CreateShipment | Consistency | Standing cost | Fits here? |
|---|---|---|---|---|---|
| A. All async, stock check over the broker | Broker round trip + reply queue on a call the user waits for | Broker x Stocks | Eventual, with a correlation dance | Request/reply plumbing, timeouts | No |
| B. All HTTP, CreateShipment calls every service | Sum of 5 calls | 99.9%^5 = about 99.5% | Strong per call | Simple to trace | No |
| C. Sync at the boundary, events behind it | One HTTP call to Stocks | Shipments x Stocks, about 99.8% | Strong for the check, eventual behind it | Outbox, idempotent consumers, DLQ alerts | Yes |

- **A:** the stock check blocks the user. Moving it to the broker rebuilds request/reply with worse
  latency and more failure modes. It buys nothing.
- **B:** an email or analytics outage would stop shipments from being created. The least critical
  services would take down the most critical flow.
- **C:** keeps the one call the user needs and isolates every side effect behind the broker the team
  already runs.
- Doesn't discriminate here: throughput. 20 per minute is low for every option.

## Decision

Use C: synchronous at the user-facing boundary, asynchronous behind it, ruled per edge. Notifications,
Loyalty and Analytics only consume events. None of them call Shipments back.

### Edge matrix

| # | Edge (caller → callee: operation) | Ruling | Contract | Transport | Budget | Dominant question | Owner |
|---|---|---|---|---|---|---|---|
| 1 | Shipments → Stocks: check stock on create | Sync | Query | HTTP (Refit), 2 s total timeout | p99 < 300 ms; Stocks down = request fails with a clear error | User blocked | Stocks team |
| 2 | Shipments → Carriers: book carrier | Async | Event `ShipmentCreated` | RabbitMQ | 2 min | Callee down → carry on | Carriers team |
| 3 | Shipments → Stocks: decrease stock | Async | Event `ShipmentCreated` | RabbitMQ | 60 s | Blast radius | Stocks team |
| 4 | Stocks → Shipments: decrease rejected | Async | Event `StockDecreaseRejected` (new) | RabbitMQ | 5 min; shipment put on hold, on-call alerted | Compensation | Shipments team |
| 5 | Shipments → Notifications: created and status emails | Async | Events `ShipmentCreated`, `ShipmentStatusChanged` (new) | RabbitMQ | 5 min | Callee less critical | Notifications owner |
| 6 | Shipments → Loyalty: grant points on delivery | Async | Event `ShipmentStatusChanged` (Delivered) | RabbitMQ | 1 h; zero duplicate grants | Blast radius + money | Loyalty owner |
| 7 | Shipments → Analytics: dashboards | Async | All shipment events | RabbitMQ | 15 min | Staleness | Analytics owner |

### Requirements on every async edge

- **Outbox for every publish** from Shipments and Stocks. Today: missing (gap 1). Required before
  Loyalty goes live, because points are money.
- **Idempotent consumers, each with a delivered-twice test.** Dedup keys: Carriers on `OrderId`
  (unique index exists, keep it); Stocks on `OrderId` (unique index exists, keep it); Notifications on (ShipmentId, Status);
  Loyalty on ShipmentId with a unique index in the points ledger; Analytics upserts by `EventId`.
- **Ordering.** `ShipmentStatusChanged` carries a per-shipment version. Consumers ignore older versions.
- **DLQ per consumer** with an owner. Alert on any message for Stocks and Loyalty, above 50 for
  Analytics.
- **Payloads.** New events carry ShipmentId, OrderId, Status, OccurredAt and Version, no email or
  address. Notifications stores the receiver email from `ShipmentCreated`, keyed by ShipmentId.
  Analytics drops personal fields on ingest.
- **Business rejections are events.** Stocks publishes `StockDecreaseRejected` instead of logging and
  acknowledging (gap 2).
- **Workflow owner.** The Shipments team owns "created, carrier booked, stock decreased" and runs a
  watchdog that alerts when a shipment has no carrier booking after 10 minutes (gap 4).

### Failure budgets

| Edge | Duplicate | Reorder | Loss | Poison | Lag |
|---|---|---|---|---|---|
| 3. Decrease stock | 0 double decreases (unique `OrderId`) | n/a, one event per order | 0 lost after the outbox; nightly stock reconciliation | Error queue after 5 tries, page in 15 min | p99 60 s |
| 6. Grant points | 0 double grants (unique ShipmentId) | Cancel after Delivered reverses points | 0 lost; nightly delivered-vs-ledger check | Error queue after 5 tries, page in 15 min | p99 1 h |

## Consequences

### Positive

- Creating a shipment depends on one other service, not five.
- Notifications, Loyalty and Analytics can be down, deployed or replaced without touching Shipments.
- New consumers need no change in Shipments.
- The silent-loss path in CreateShipment closes, and stock rejections become visible.

### Negative

- Outbox and delivered-twice tests are new work for Shipments and Stocks before Loyalty launches.
- Emails, points and dashboards are eventually consistent. Support needs a line for "points not
  showing yet".
- Four more error queues to watch, and one watchdog to run.
- The oversell window between check and decrease stays open. It is handled by compensation, not
  prevented.

## Revisit when

- `StockDecreaseRejected` exceeds 5 per week, or hits any high-value product: replace the check plus
  async decrease with one synchronous `ReserveStock` command keyed by `OrderId`.
- Stocks p99 latency exceeds 300 ms or its availability drops below 99.9% over 30 days.
- Status events exceed 50 per second sustained, or Analytics needs to replay history: consider a log
  (Kafka or Event Hubs) for Analytics only, with a written budget.
- One team takes ownership of the whole order-to-delivery flow: consider orchestration.
- Review date: 2027-05-11.
