# Extraction path: after a trigger is validated

Use this only after `extraction-triggers.md` validated a trigger and `cost-model.md` showed the
benefits outweigh both ledgers. Extract one module. The ADR names it.

## 1. Pick the first extraction for learning

The first extraction teaches the organization to run a service: a pipeline template, a service
template with logging, tracing, health checks and resilience defaults, a contract review habit, a
runbook format, an on-call guide, and a rollback that has run for real. The service is almost a
by-product.

A good first candidate:

- **Low data entanglement**: few shared tables, no cross-module transactions.
- **Tolerant of failure**: when it breaks, the product degrades instead of dying.
- **Real traffic**: enough load to teach timeouts, back-pressure and capacity.
- **One owner**: one team owns the service, its pipeline and its pager.
- **Finishable**: fully cut over within one or two quarters, old code deleted.

Example: shipment notifications (status emails and SMS) go first; every shipment event flows through
them, and a failure means a late message. Route planning, the module with the scaling trigger, goes
second, on a road that is already paved. Starting with the core stacks every unknown on the revenue
path.

## 2. Prepare inside the app

- The module already owns its schema, talks only through its public contract, and no other module
  reads its tables. If not, fix that first, in-process. A network is the most expensive place to find
  a wrong seam.
- Distributed tracing (OpenTelemetry) already covers calls between modules, so the first trace across
  a network looks familiar.
- Cross-module transactions that touch this module are redesigned: the module's write commits alone,
  the other side reacts through an outboxed event.

## 3. Extract into the same solution first

- Add a host project for the service in the same repository and solution. Reuse the module's Domain,
  Features, Infrastructure and PublicApi projects. Separate repositories and versioned contract
  packages come later, if ever.
- Give the service its own database (move the module's schema). Data other modules need flows through
  events with an outbox, or CDC, plus reconciliation.
- The microservices template layout (one folder per service with Domain, Features, Infrastructure,
  PublicApi and Host projects, plus a gateway host) shows the target shape.

## 4. Replace calls in two passes

1. Replace in-process calls with synchronous HTTP or gRPC calls. They feel closest to the method calls
   being replaced. Every hop gets a timeout, retries with backoff, a circuit breaker and tracing (see
   dotnet-add-resilience, December pack).
2. Move in-process events to a broker. Outbox on the publisher, idempotent consumers, a dead-letter
   queue with alerts. Then turn calls that don't need an answer now into messages.

## 5. Put a gateway in front

A reverse proxy (YARP or the cloud's gateway) gives clients one entry point and becomes the routing
facade for the migration.

## 6. Run it as a strangler fig with checkpoints

- **Traffic dial**: route 1%, 10%, 50%, 100% of the module's traffic to the service, per endpoint.
  Rollback is turning the dial to zero, in minutes, without a deploy.
- **Shadow reads**: compare old and new results before moving live traffic.
- **Checkpoints each quarter**, with numbers: share of traffic on the new path, lines deleted from the
  app, incidents at the new seam, sync lag.
- **Abort criteria agreed before starting**: for example, shadow-read mismatch above 0.5% at the first
  checkpoint, spend above 150% of the estimate, or p99 on the affected path worse by more than an
  agreed number of milliseconds for two weeks at the 50% dial. Hitting one dials traffic to zero and
  the ADR records what was learned.
- **Delete the old path.** Old code still present is double maintenance and a standing temptation to
  roll back by neglect.

## 7. Gate before the second extraction

Start the next one only when: the pipeline and service templates exist and a second team reused them,
the service survived a quarter of on-call with a working rotation, at least one rollback and one
contract change shipped without breaking a consumer, and the old code is gone.
