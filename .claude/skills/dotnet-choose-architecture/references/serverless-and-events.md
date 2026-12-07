# Serverless at the edges, events per workflow

Neither is a system shape. Serverless carves 1-3 spiky jobs out of the app. Events are chosen one
workflow at a time. The modular monolith stays the center.

## The 4-signal test for a serverless carve-out

A job qualifies only with all four signals. Two of four is a no.

1. **Spiky beyond your provisioning.** Peak/median load of 10:1 or more. Example: label rendering runs
   flat all day, then the morning dispatch window needs 40,000 labels in 20 minutes. Sizing the app
   for the spike pays for idle capacity all day; sizing for the average slows every API call during
   the spike.
2. **Off the request path.** The job runs beside user traffic, not inside it. Nobody holds an HTTP
   request open waiting. That is why cold starts don't matter here: 2 seconds on a batch is noise, 2
   seconds inside a checkout request is an SLO breach.
3. **Stateless per call.** Input in, artifact out: a shipment in, a PDF label out. If the job needs the
   module's in-memory state, a long-lived connection pool, or reads of the app's tables to make sense,
   it is an organ of the module, not a carve-out candidate.
4. **Retryable, detached from transactions.** Failure means "run it again", never "roll back the
   order". Anything that must commit atomically with domain writes stays in the app.

Usual candidates: label and document rendering, invoice runs at month end, bulk imports (carrier rate
cards, product catalogs), scheduled recalculations. Usual non-candidates: rate quotes during checkout
(on the request path), stock reservation (inside a transaction), anything whose logic changes with
every rules change (it belongs with its module).

## Size check and price

Passing the 4 signals makes a job eligible. Size and price decide when.

- **Size**: peak items x CPU time per item. 40,000 labels in 20 minutes is about 33 per second; at
  200 ms CPU each that is about 7 cores busy for 20 minutes and almost nothing the rest of the day.
  5,000 labels in 20 minutes is about 4 per second, under one core.
- **Price the carve-out**: a second deployment pipeline, a second observability surface, IAM and
  secrets plumbing, a dead-letter queue with alerts, and per-invocation pricing modeled from the real
  item count (date the figure). A steady workload moved to functions can cost more than the instance
  it left.
- **Small spike**: if the peak fits in the headroom of the instances you already run, or in 1-2 extra
  instances scaled for the window, a queue plus a background worker inside the same deployable is
  cheaper to own. Use the same message contract, so moving it to a function later is a small change.
- **Large spike**: when sizing for it means paying for idle capacity all day, or the spike measurably
  slows the API (p99 during the window vs outside it), carve it to functions.

## Ops gate

A function that fails at 2 a.m. with no dead-letter queue, no alert and no retry policy is an outage
nobody sees. Before the first carve-out, the team needs:

- Retry policy with backoff, and a dead-letter queue.
- Alerts on dead-letter depth and on the age of the oldest message.
- Idempotent processing (the same message twice produces one label).
- Trace correlation from the app's request to the function run.

If the team has never run any of this, carve the most forgiving job first: batch, retryable, where
late means "labels at 6:40 instead of 6:20", not "orders lost". It becomes the training ground for the
async habits a later extraction needs.

## The seam matters more than the function

Carve along the module contract:

1. The app records "label requested" (shipment id, label version, the data the label needs) in its
   outbox, in the same transaction as the shipment change.
2. A publisher sends it to a queue. The function renders the PDF, stores it under a deterministic name
   (shipment id + label version), and sends "label rendered".
3. The owning module consumes "label rendered" idempotently and updates the shipment.

Never let the function query the app's database or call back into internal endpoints for data. That
spreads one module across two runtimes and gives distributed coupling with none of the benefits.
Avoid function-to-function call chains: a carved batch job comes back into the app in a sprint, a web
of functions calling each other takes a quarter.

## Which workflows earn events

Three profiles earn events:

- **Fan-out**: one fact, many independent reactions. `ShipmentCreated` triggers stock decrement,
  carrier booking, a customer notification and analytics. As direct calls, the publisher knows every
  consumer and each new consumer edits the hottest path.
- **Audit-shaped**: the business asks for "everything that happened to this shipment". Events give the
  history as a by-product.
- **Volatile tail**: a stable workflow followed by reactions that change every month (post-delivery
  notifications, loyalty points, marketing experiments). An event at that seam keeps experiments out
  of the core flow.

Keep a workflow as calls when it is linear and the caller waits on the answer. The test: if the
emitter must know the outcome to continue, it is a call. Creating a shipment needs the stock check
result, so `CheckStock` is a call. A system where more than about 1 in 5 cross-module workflows is
event-coupled is on the aggressive end; resist eventing linear flows "for consistency".

Events are the hardest choice to back out of. Consumers attached over time form an undocumented web,
so each event-coupled workflow is a door you mostly close.

## In-process events: rehearse the real rules

Inside a modular monolith, events are in-process (an in-memory dispatcher). No broker until the first
consumer runs in another process. Keep the rules that a broker will later enforce:

- Handlers are idempotent.
- No handler relies on ordering between events.
- No handler assumes it runs in the publisher's transaction or shares its state.

If a reaction must happen in the same transaction, make it a direct call. That is honest about the
coupling.

## Outbox and idempotent consumers: a requirement, not an option

On every async link (an in-process event whose reaction must not be lost, a queue message to a
function, a broker message between services):

- **Outbox**: the message is written as a row in the same database transaction as the state change. A
  background publisher sends it and marks it sent. If the transaction rolls back, there is no message;
  if the publisher crashes, the row is still there.
- **Idempotent consumer**: delivery is at-least-once, so every consumer must handle the same message
  twice. Record processed message ids in an inbox table with a unique constraint, or use a natural
  business key with a unique constraint.

Flag these as dual writes in the ADR or review:

- `SaveChanges` followed by "publish to the bus" (a crash between them loses the message).
- Publish first, then `SaveChanges` (a failed save leaves a message about something that never
  happened).
- In-process events dispatched after `SaveChanges` whose handlers do writes that must happen (stock
  decrement, carrier booking): a crash between commit and handler loses the reaction.

State the requirement in the ADR; per-edge details (thin vs fat events, orchestration vs choreography,
broker choice) belong to dotnet-choose-communication-style.
