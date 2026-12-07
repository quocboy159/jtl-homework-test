# 0001. Modular monolith with one serverless document job; no microservices for 12 months

**Status:** Accepted
**Date:** 2026-11-11

## Context

We build a B2B logistics SaaS for e-commerce merchants: orders imported from merchants' shops,
shipments, carrier bookings and tracking, warehouse stock, and monthly billing. A 5-month pilot runs
today as one ASP.NET Core app with folders per area and one PostgreSQL database.

People
- 8 developers in 2 squads: Fulfilment (Orders, Shipments, Stocks) and Network (Carriers, Billing).
- Plan: a third squad (about 12 developers) in 18 months. Forecast.

Load
- Pilot, 35 merchants: API peak 18 requests/s, carrier tracking webhooks peak 40/s. Measured.
- 1,500 merchants in 24 months: API peak about 400 requests/s, webhooks about 1,200/s. Forecast,
  scaled linearly from the pilot.
- Customs documents: 20,000 commercial invoices and customs forms rendered in the 30 minutes before
  the 16:00 carrier cut-off, near zero the rest of the day. During that window in the pilot, API p99
  rose from 180 ms to 900 ms. Measured.
- Month-end invoices: about 1,500 PDFs on the 1st of the month. Forecast.

Consistency
- Accepting an order reserves stock and creates the shipment in one transaction. A shipment without
  reserved stock is a lost sale; reserved stock without a shipment blocks inventory.
- Billing must never charge a merchant twice for the same shipment.

Ops and deploys
- One CI/CD pipeline, container hosting on a managed platform, OpenTelemetry traces to one backend.
- No message broker in production. No formal on-call rotation (two developers on call in business
  hours).
- 3-4 deploys a week. Median lead time 2 hours: 35 minutes of tests, the rest a manual staging check.

Constraints
- EU data residency. Existing cloud commitment. General availability in 5 months.

Proposal under review
- The head of engineering proposed 6 microservices on Kubernetes with Kafka, so squads can deploy
  independently and Carriers can scale on its own.

Evidence reviewed
- Deploy data for 8 weeks: no release was blocked by another squad's change; lead time is test and
  manual-check time, not queue time.
- Per-module CPU for 4 weeks: all modules peak together on weekday mornings except the customs window.
- Incidents: 3 in the pilot, all slow queries in Orders. None crossed modules.

## Options considered

| Criterion (weight) | Monolith | Modular monolith | Microservices |
|---|---|---|---|
| Team fit (high) | OK for 2 squads now, erodes with a third | 2-3 squads, clear ownership per module | Pays off with several squads on different schedules; we have 2 that don't block each other |
| Ops cost (high) | Lowest | Low: one pipeline, one rotation | 6 pipelines, broker, tracing across hops, on-call per service; we have no rotation |
| Consistency (high) | Transactions | Transactions, order acceptance stays atomic | Order acceptance becomes a saga with compensations |
| Scaling (medium) | Scale out | Scale out; 400 requests/s fits a few instances | Per service; no measured divergence except the customs window |
| Reversibility (medium) | Boundaries erode | Modules extract later along proven seams | Hard to merge back |
| Time to GA (medium) | Fastest | Fast: regroup the pilot's folders | Slowest: platform work before features |
| Single-request latency (none) | Same | Same | One extra hop per call; doesn't favor any option |

- **Monolith**: the pilot today. Folders already blur: Billing reads Shipments tables directly.
- **Modular monolith**: keeps transactions and one pipeline, and makes a later extraction a project
  instead of a rewrite.
- **Microservices**: triggers checked. Independent deploys: no queue data, no blocked releases.
  Differential scaling: correlated load, except one document job. Team autonomy: 2 squads, no
  measured blocking. Fault isolation: no cross-module incidents. Technology fit: none. No trigger is
  validated.

Serverless candidates (4-signal test: spiky, off the request path, stateless per call, retryable):

| Job | Spiky | Off path | Stateless | Retryable | Result |
|---|---|---|---|---|---|
| Customs documents at cut-off | 20,000 in 30 min, near zero otherwise | Yes | Shipment data in, PDF out | Yes | Qualifies. Size: about 5 cores for 30 min, and it doubles API p99. Carve out. |
| Month-end invoice PDFs | Yes | Yes | Yes | Yes | Qualifies, but 1,500 PDFs fit in current headroom. Background worker in the app. |
| Carrier rate quotes at checkout | No | No: a merchant waits | Needs rate tables | Yes | Stays in Carriers module. |

Events per workflow:
- `OrderAccepted` fan-out (customer notification, analytics, billing usage record): in-process events.
- Shipment status history (audit-shaped): recorded from status events.
- Order acceptance (stock reservation + shipment creation): linear, caller needs the result. Calls,
  one transaction.

## Decision

We build a modular monolith: one deployable with 5 modules (Orders, Shipments, Carriers, Stocks,
Billing). We will not split into microservices for the next 12 months. Customs document rendering
moves to a queue-triggered function. Kubernetes and Kafka are not part of this decision; hosting stays
on the current container platform.

Boundary rules:
- Each module owns its PostgreSQL schema and DbContext. No module reads, joins or writes another
  module's tables. Billing stops reading Shipments tables and uses `Modules.Shipments.PublicApi`.
- Modules talk through their PublicApi project (interface + DTOs) or in-process events. Internals are
  `internal`.
- An architecture-test project fails the build on any reference from one module's Features or
  Infrastructure to another module's internals.
- Atomic cross-module workflow, kept in one transaction: order acceptance (Orders + Stocks +
  Shipments). It is listed here because it is the hardest seam to extract later.

Edge carve-out:
- Shipments records "customs documents requested" (shipment id, document version, the data the forms
  need) in its outbox in the same transaction as the shipment change. A publisher sends it to a queue.
- The function renders the PDFs, stores them under shipment id + document version, and sends "customs
  documents rendered". It never reads the app's database.
- Before go-live: retry with backoff, dead-letter queue, alerts on dead-letter depth and oldest
  message age, trace correlation from the app.
- Month-end invoices run as a queue-backed background worker inside the app, with the same message
  shape.

Async links:
- Every async link (the customs queue, in-process events whose reactions must happen such as the
  billing usage record) uses an outbox row written in the same transaction as the state change, and
  idempotent consumers. The pilot's "save, then publish" in Orders is a dual write and is replaced.

Dissent:
- The head of engineering argues that two squads will step on each other in one deployable, and that
  splitting now is cheaper than splitting later with 1,500 merchants on the system. Weighed: in 8
  weeks no release was blocked by the other squad; lead time is test time, which module-scoped CI
  addresses; extraction along enforced module boundaries costs one to two quarters per module later,
  while 6 services cost 6 pipelines and on-call rotations from day one with 8 people. The first two
  triggers below are the ones that would prove this dissent right; the head of engineering owns
  watching them.

## Consequences

**Positive**
- One pipeline, one on-call setup, one stack trace for 5 modules; GA date holds.
- Order acceptance stays a single transaction; no saga or compensation logic.
- The customs spike stops slowing the API without scaling the whole app for 30 minutes a day.
- Module boundaries are enforced by the build, so a future extraction starts from clean seams.

**Negative**
- A bad deploy affects all modules. Mitigation: feature flags and fast rollback.
- All modules share one runtime and scale together.
- A second deployment pipeline and a queue to operate for the customs function.
- Two weeks of regrouping the pilot's folders into modules, and removing Billing's direct reads.
- Squads must coordinate releases until module-scoped CI ships.

## Revisit when

- Deploy queue p90 above 2 hours for 4 consecutive weeks after module-scoped CI and a merge queue
  have shipped. (Independent deploys.)
- The third squad exists and is blocked by another squad's release more than twice a month for a
  quarter. (Team autonomy.)
- Carrier tracking ingest uses more than 10x the CPU of the rest of the app for a month and causes the
  scale-out events. (Differential scaling; first extraction candidate.)
- One module causes 2 or more incidents in a quarter that take down other modules, after a separate
  worker pool and rate limits for ingest are in place. (Fault isolation.)
- The customs function's logic changes more than once a month, or its dead-letter rate stays above 1%
  for a week: move it back into the Shipments module as a background worker.
- Review date: 2027-05-11 (halfway through the 12-month deferral), or earlier if a trigger fires.
