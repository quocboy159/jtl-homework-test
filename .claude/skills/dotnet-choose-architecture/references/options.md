# The options: what each shape buys and costs

Microservices solve an organizational problem first, not a performance problem. Keep that sentence in
front of every option below.

| | Monolith | Modular monolith | Microservices |
|---|---|---|---|
| Deployment | One artifact | One artifact | One per service |
| Boundaries | Convention | Enforced modules, one database, schema per module | Network, separate databases |
| Consistency | Transactions | Transactions | Sagas, eventual consistency |
| Debugging | One stack trace | One stack trace | Distributed tracing across hops |
| Needs platform work | No | No | Yes: pipelines, tracing, broker, gateway, on-call per service |

## Monolith

One app, one database, boundaries by convention (folders, namespaces).

- Buys: the lowest cost to build, test, deploy and debug.
- Costs: boundaries erode quietly. After a year, any handler reads any table, and extraction becomes a
  rewrite.
- Fits: one small team, a small domain, a short life (prototype, internal tool, event app).
- Upgrade path: enforce boundaries (below) the day a second business area grows its own rules.

## Modular monolith (the default)

One deployable split into modules by business area, with boundaries the build enforces.

Boundary rules (all of them, or it is a monolith with folders):

- Each module owns its schema and its DbContext. Shipments tables live in `shipments.*`, Stocks tables
  in `stocks.*`.
- No module reads, joins or writes another module's tables. Not even "just for a report". Reports use a
  read model fed by events or a reporting query owned by one module.
- Modules talk only through a public contract project (an interface plus DTOs, for example
  `Modules.Stocks.PublicApi`) or through in-process events. Internals stay `internal`.
- Calls between modules are in-process method calls by default. No HTTP between modules of one app.
- Cross-module workflows that must commit atomically (create shipment + reserve stock) are listed by
  name. While modules share one database they can share a transaction; these are the seams that cost
  the most to extract later, so the list is part of the ADR.
- Enforce with project references (a module's Features project references other modules' PublicApi
  only) and an architecture-test project (NetArchTest or ArchUnitNET) that fails the build on a
  forbidden reference.

What it buys: one pipeline, one on-call rotation, one stack trace, transactions where you need them,
in-process speed, and modules that can be pulled out later along seams that already proved stable.

What it costs: one deployable (a bad deploy affects all modules), one runtime and stack for all
modules, shared scaling (you scale the whole app). Scaling out a stateless ASP.NET Core app to 10-20
instances behind a load balancer is routine, so the shared-scaling cost rarely bites before a
specific workload diverges.

## Microservices

One deployable and one database per service, communication over the network.

- Buys: independent deploys per team, independent scaling per service, fault isolation, a different
  runtime where a workload needs one.
- Costs: per service, a pipeline, dashboards, alerts, runbooks, an on-call rotation, contract
  versioning, data sync, timeouts and retries on every hop, sagas instead of transactions. See
  `cost-model.md`.
- Fits: several teams that must deploy on their own schedules, or one workload with a validated
  trigger (`extraction-triggers.md`). Extract one service at a time.

### Team-count arithmetic

Shared-pipeline pain grows with the number of teams and merges, not with the number of users.

- 8 teams, 40 developers, 20-25 merges a day, a 40-minute pipeline, 3% of merges break main: a red
  main roughly every other day, and every red main stalls all 8 teams.
- 1 team, 6 developers, about 5 merges a day, same pipeline and failure rate: a red main about once a
  week, stalling only the team that broke it.

The first case can produce a deploy-contention trigger (after the pipeline fixes in
`extraction-triggers.md`). The second cannot. One team gains no autonomy from splitting its own work
into services: it owns every pipeline and every pager.

## Serverless functions (edge carve-out)

Not a system shape for a product team. A relief valve for 1-3 jobs that pass the 4-signal test in
`serverless-and-events.md`. The core stays in the app.

## Event-driven workflows (per-workflow choice)

Not a conversion of the whole system. Event-couple the workflows that are fan-out, audit-shaped or
have a volatile tail; keep linear flows as calls. See `serverless-and-events.md`.

## Hosting and tooling are separate decisions

Kubernetes, App Service, Container Apps, ECS, plain VMs: each can host a modular monolith or
microservices. Pick the host by what the team already operates and what the workload needs. A cluster
nobody on the team has run is an ops cost, not an architecture. Kafka, RabbitMQ and service meshes
follow the communication decisions (dotnet-choose-communication-style), not the other way around.

## Is it already a distributed monolith?

Ask these 5 questions about an existing services system:

1. Do several services have to be deployed together?
2. Do services share a database (or read each other's tables)?
3. Do most user requests chain through 3 or more services synchronously?
4. Does a schema change in one service require a coordinated change in another?
5. Is there one integration test suite that has to start everything?

Two or more "yes" answers: you pay the microservices bill without the autonomy. Options, cheapest
first:

- Merge services that always deploy together and share data into one deployable with modules. This is
  a valid ADR outcome ("Merge Carriers and Shipments services into one modular app").
- Give each remaining service its own data and replace read-through calls with local read models fed
  by events.
- Break 3+ hop sync chains: move work that doesn't need an answer now to async messages with an
  outbox and idempotent consumers.

## The cost of changing your mind

Choose the option you can back out of cheaply when the evidence is thin.

- Monolith to modular monolith: weeks of regrouping, done module by module between features.
- Modular monolith to one extracted service: one to two quarters per module, cheaper when the module
  already owns its schema and talks through a contract.
- Microservices back to one app: the most expensive direction. Services drift apart in stack, data
  model and contracts, and merging means rediscovering every implicit dependency.
- Event-coupled workflows back to calls: expensive. Consumers attached over time form an undocumented
  web, and each one has to be found and turned into an explicit call.
