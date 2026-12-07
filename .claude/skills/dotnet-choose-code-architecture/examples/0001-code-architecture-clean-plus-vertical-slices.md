# 0001. Use Clean Architecture with Vertical Slices for the shipping API

## Status

Proposed

## Date

2026-11-11

## Context

- New ASP.NET Core API (.NET 10, Minimal APIs, EF Core 10, PostgreSQL) for a logistics company. One
  deployable; the system shape was decided earlier (single app, no microservices).
- Team: 4 developers. 3 know N-layered well, 2 have used vertical slices, nobody has run classic Clean
  Architecture in production.
- Business areas:
  - **Shipments:** real rules. 7 statuses (Created, Processing, Dispatched, InTransit, Delivered, Received,
    Cancelled) with allowed transitions; cancellation only before dispatch.
  - **Orders:** real rules. An order can't ship more items than were ordered; partial shipments allowed.
  - **Stocks:** one invariant: reserved quantity never exceeds available quantity.
  - **Carriers:** mostly CRUD (name, contacts, service areas), plus rate tables per carrier contract.
- Integrations besides the database: 2 carrier APIs (labels and tracking) now, a third planned next year.
  None replaced yet.
- Change so far is feature-shaped: new use cases ("split a shipment", "re-route a shipment") rather than
  new fields.
- Expected life: several years; the team may grow to 6-8 developers.
- Safety net: integration tests against PostgreSQL in a container, unit tests for domain rules.
- A teammate proposed a classic 4-project Clean Architecture with a repository per entity and MediatR.

### Assumptions to confirm

- The team stays under 10 developers in the next 12 months (one team, one deployable).
- Carrier rate differences are numbers in rate tables, not different pricing logic per carrier.
- Nobody needs to run domain rules outside this API (no shared Domain package for other apps).

## Options considered

| Criterion | Weight | N-layered | Classic Clean (4 projects) | Lean VSA (1 project) | Clean + VSA |
|---|---|---|---|---|---|
| Change locality | High | Poor: ~9 shared files per feature | Poor: 4 projects per feature | Best: one folder | Best: one folder + Domain |
| Rules protected and testable | High | Poor: rules scattered in services | Best | Weak: rules in handlers | Best: rich Domain |
| Ceremony per feature | Medium | Low | High: interfaces, repositories, DTO hops | Lowest | Low to medium |
| Onboarding to the structure | Medium | Best | Slow | Good | Good |
| Agent context per change | Medium | Highest | High | Lowest | Low |
| Exit cost | Low | Cheap | Moderate | Cheap | Moderate |

Criteria that don't discriminate: latency and throughput. They depend on queries, indexes and caching,
not on the folder layout.

- **N-layered:** the team knows it, but Shipments and Orders rules would spread across services, and every
  new use case would touch a fat `ShipmentService` and its repository.
- **Classic Clean (4 projects):** protects the rules, but each feature costs a command, handler, repository
  interface and implementation across 4 projects. The ceremony buys little for the Carriers CRUD screens.
- **Lean VSA (1 project):** fastest to start, but 3 areas already have rules that several use cases share,
  and a third integration is coming. Two split triggers have already fired.
- **Clean + VSA:** keeps the rules in one Domain project and puts each use case in one folder.

## Decision

Use Clean Architecture combined with Vertical Slices:
- `Shipping.Domain`: entities with factory methods and behavior, no public setters. `Shipment` owns its
  status transitions; `Order` checks shipped quantities; `ProductStock` guards the reservation invariant.
- `Shipping.Infrastructure`: DbContext per area, EF Core configurations, migrations, carrier API clients.
- `Shipping.Features`: one folder per use case named as a verb (`CreateShipment`, `CancelShipment`,
  `SplitShipment`) with endpoint, handler, validator and mapping files.
- `Shipping.Host`: composition root.

Per area:

| Area | Style | Why |
|---|---|---|
| Shipments, Orders, Stocks | Rich Domain; handlers load, call the entity method, save, map | Rules shared by several use cases |
| Carriers | Thin slices; DbContext in the endpoint for CRUD; rate tables as data | Forms-over-data, no rules |
| Carrier integrations | One client per carrier API in Infrastructure, behind a small interface | 2 APIs now, 1 planned |

Positions:
- No repository per entity. Handlers use the DbContext; `DbSet` is the repository and `DbContext` the unit
  of work. Queries used by 3+ slices become `IQueryable` extension methods.
- No MediatR. Endpoints validate and call a plain handler class. Logging and exception handling live in
  middleware.
- Handler interfaces only if registration needs them; no interfaces just for mocking. Handlers are tested
  through integration tests on PostgreSQL, domain rules through unit tests.
- Uniform across areas: one result type and error-to-HTTP mapping, one logging shape, the same test
  frameworks and naming.

Dissent: the teammate who proposed classic Clean Architecture said "repositories keep EF Core out of the
business logic and make handlers easy to unit test." Answer: the business logic lives in the Domain project,
which has no EF Core reference; handlers only coordinate and are covered by integration tests. Trigger that
would prove the dissent right: a second storage technology for the same entities, or handlers that need
more than a few lines of query code repeated across 3+ slices.

## Consequences

### Positive

- A typical feature touches one folder plus, at most, one Domain entity.
- Status, quantity and stock rules live once and are unit-tested without a database.
- An agent can load the whole Domain project before changing a feature.
- Carriers CRUD stays cheap: no handler, repository or command per screen.

### Negative

- 2 developers need a short walkthrough of the slice layout and the Domain rules.
- Features reference EF Core directly; strict Clean Architecture inversion is broken on purpose.
- Some DTO and mapping code is duplicated between slices by design.
- Exit cost: moderate. Moving back to layers or to full ports and adapters is 2-5 weeks per area.

## Revisit when

- The median feature PR over the last 20 touches more than one feature folder plus Domain.
- A business rule is found copied into 2+ handlers in review (move it to Domain; revisit if it keeps happening).
- 3+ carrier integrations exist and one has been replaced: consider full ports and adapters for carriers.
- Pricing needs different code per carrier contract (not just different numbers) for 3+ contracts: consider
  a plugin seam for pricing.
- The team grows past 10 developers or a second team joins: consider splitting into modules
  (`dotnet-choose-architecture`).
- Review date: 2027-05-11.
