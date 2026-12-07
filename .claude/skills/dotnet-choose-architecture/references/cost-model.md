# Cost model: one-time vs forever

A validated trigger says extraction could help. The cost model says whether the help is worth it.
Fill both ledgers for every candidate. A proposal that can't fill them is not ready.

## Two ledgers

- **One-time** (large, but it ends): engineering time to carve the code out, data migration and the
  dual-run period, contract design, moving consumers, shadow reads, deleting the old path.
- **Forever** (smaller per month, never ends): infrastructure baseline for another deployable, the
  latency and failure tax per hop, contract maintenance, a second on-call rotation, data
  synchronization, cognitive load.

Teams estimate the first ledger and skip the second. That is backwards: the forever ledger compounds.
A modest monthly cost over five years is usually bigger than the migration budget.

## The latency and failure tax per hop

An in-process call costs nanoseconds and cannot half-fail. The same call over the network costs
roughly 1-5 ms at p50 inside one region, much more at p99 under load, and gains new failure modes:
timeouts, partial failure, retries that need idempotency, connection-pool exhaustion. Every hop needs
a timeout, a retry policy, a circuit breaker and tracing, paid once in code and forever in behavior.

Check the budget: on a path with a 30 ms p99 budget, a 5 ms hop spends 17% of it on every request.
On a path with a 2-second budget, the same hop is noise.

## The second on-call rotation

A production service needs a humane rotation of 4-6 engineers. If the owning team has 5 people, they
now carry two pagers: the service and the module boundary it talks to. Price it in attention: about
15% of a 5-person team, every week, plus the hire you make when paging fatigue drives someone out.
This is the line leadership never sees and engineers never forget.

## Data synchronization is a product you now run

The extracted service will need data the app still owns (order status, customer names, carrier
codes). That means a pipeline (outbox or CDC), lag monitoring, reconciliation jobs, and backfill
tooling for the day the pipeline breaks. It is a permanent component with its own failure modes.

## Worksheet

One column per candidate. Every cell gets a number or an estimate you can defend (within 2x is fine).
Price infrastructure from your cloud calculator and write the date next to the figure.

| Cost line | Ledger | Example: extract carrier tracking ingest |
|---|---|---|
| Extraction engineering | One-time | 3 engineers x 1 quarter |
| Data migration and dual-run | One-time | 6 weeks of dual writes to old and new store, shadow reads |
| Latency tax on affected paths | Forever | Tracking page reads add one hop: +3 ms p50 on a 400 ms budget, acceptable |
| Infrastructure baseline | Forever | Ingest workers, queue, separate database (priced, dated) |
| Contract maintenance | Forever | Tracking event versioning, deprecation windows: about 0.2 of an engineer |
| Second on-call rotation | Forever | 5-person rotation for ingest |
| Data synchronization | Forever | Shipment reference sync and nightly reconciliation: 1 engineer-week per quarter |
| Cognitive load | Forever | +1 pipeline, +1 dashboard set, +1 runbook, +1 security review cycle |

## Benefits: with numbers or not at all

- Deploy frequency gained: team-days per month recovered, from the queue data.
- Infrastructure saved by right-sizing: stop scaling 6 modules to feed 1.
- Blast radius reduced: incidents per year x measured cost per incident.
- Revenue-shaped benefit: a signed deal that needs an SLA or isolation the shared app can't offer.

A benefit without a number is a hope, and hopes don't offset invoices. If the benefits column stays
empty after a real attempt, the model has answered: not yet. Write that down as a "not yet" ADR.
