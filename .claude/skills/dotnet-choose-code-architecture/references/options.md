# The options in detail

Each option below: what the layout looks like, what it buys, what it costs, the signals that it stopped
fitting, and the team it fits. Use these lines for the 1-2 sentences per option in the ADR.

## N-layered (controller, service, repository)

Layout: `Controllers/`, `Services/`, `Repositories/`, `Models/`, sometimes one project per layer.

Buys:
- Everyone knows it. A new developer knows where to put code on day one.
- Near-zero design effort for forms-over-data: entities map to screens, rules are mostly validation.

Costs:
- Technical folders. To change "Create Shipment" you touch the controller, service interface, service,
  repository interface, repository, DbContext, DTOs and entity: about 9 files, most of them shared.
- Controllers and services grow fat. A `ShipmentsController` with 10 actions is normal after a year; adding
  one more method is always easier than extracting a class.
- A service and repository per entity leaves no home for cross-entity queries ("shipment with items and its
  order"). You get fat repositories that know other entities, or tiny ones with 1-2 methods, and service
  methods that call 3 repositories and cause N+1 queries.
- Rules scatter across services. Entities are anemic. Nothing stops a controller from calling a repository.

Rot signals (check each module, not the whole app):
- **Sinkhole:** trace 10 requests. If 8 service methods only forward to the repository, the middle layer is a tax.
- **Entity ripple:** one new field touches 6-8 files. Fine at 2 changes a month, painful at 2 a day.
- **Rules leaking into controllers:** developers under deadline put the rule where the whole request is visible.

Move a module when 2 signals fire together and its change rate is rising. One signal alone is not a reason.

Fits: 1-3 developers, simple CRUD, prototypes, a team that only knows this style, an existing app with no pain.

## Classic Clean Architecture (4 projects)

Layout: `Domain`, `Application` (`Commands/`, `Queries/`, handlers, repository interfaces), `Infrastructure`
(repositories, DbContext, external clients), `Presentation` / `WebApi`.

Buys:
- Dependencies point inward. Domain can't call Application; Application can't see Infrastructure types.
- Domain rules are testable without a database or HTTP.
- External systems sit behind interfaces, so a vendor change stays in one adapter.
- Discipline out of the box, which most teams don't get from N-layered.

Costs:
- One feature spreads over 4 projects and 5-7 files: endpoint, command, handler, repository interface,
  repository, DTOs, mapping.
- Ceremony per feature: interfaces, repositories, DTO hops. Ports and adapters add roughly a third to a half
  more files to a module; on a CRUD module that can double the code for zero behavior change.
- Learning curve and setup time. Ceremony applied where it buys nothing teaches the team to treat
  architecture as ritual, and they skip it where it matters.
- Technical folders inside `Application` (`Commands/`, `Queries/`, `Handlers/`) bring back N-layered's scatter.

Note: Clean Architecture is about which classes may depend on which, not about the number of projects.

Fits: 4-10 developers, a rich domain, several external integrations, a multi-year product. Most teams get
the same benefits with fewer hops from Clean + VSA.

## Lean Vertical Slices (one project)

Layout: one web project; `Features/<Area>/<UseCase>/` per use case; `Entities/` and `Database/` folders.
See `clean-plus-vsa-layout.md`.

Buys:
- A change arrives as a unit and ships as a unit: one folder.
- The least ceremony and the smallest context an agent must read.
- Cheap to exit: splitting into projects or regrouping is moving files.

Costs:
- Rules have no protected home. They sit in handlers and endpoints, and the second slice that needs a rule
  tends to copy it.
- Consistency (errors, logging, validation) needs a shared chassis that someone has to keep.
- A large app has many small files; folder discipline matters.

Fits: a small CRUD service, an internal tool with few rules, a prototype, a microservice with a handful of
endpoints, 1-3 developers. Split triggers are in `SKILL.md` and `clean-plus-vsa-layout.md`.

## Clean Architecture + Vertical Slices (default)

Layout: `Domain` and `Infrastructure` projects stay from Clean Architecture; Application and Presentation
merge into one Features project with a folder per use case.

Buys:
- Change locality of slices: one folder per feature, plus the Domain entity it calls.
- Protected rules: state transitions, pricing and invariants live once, on entities and domain services.
- Fast domain onboarding: use cases are named as verbs, so the folder list reads like the product's features.
- A Domain project small and stable enough that an agent can load all business rules before a change.

Costs:
- Some onboarding for developers who only know N-layered.
- Handlers use the DbContext directly, which breaks strict inversion on purpose. The trade is fewer
  abstractions over EF Core in exchange for EF Core types in the Features project.
- More projects than lean VSA. Infrastructure is small when the database is the only integration; keep it
  anyway so migrations and EF configuration stay out of Features.

Fits: most new apps that will live for years, modules of a modular monolith, teams of 3 or more.

## Full ports and adapters for one module

Not a whole-app choice. Pay for it in a module when 2 of 3 hold:
1. Many external integrations (for example 3+ carrier APIs with rate shopping and label printing).
2. Long-lived core rules (dispatch and pricing rules that outlive every integration).
3. Adapter churn you can name from history (a carrier contract ended and the integration was replaced).

One of 3: a plain, well-tested Domain gets most of the benefit. The premium is easy to add later to a module
with decent seams and painful to remove, so "not yet" is the cheaper mistake for borderline modules.

## Plugin seam (core plus plugins) inside a module

Fit test, all three must be yes:
1. The variance is split by an external party: per customer, per carrier contract, per country.
2. The core workflow is stable: it changed a couple of times while the variants changed many times.
3. New variants keep arriving on a business schedule.

If the variance is only numbers (discount percentages, rate tables, thresholds), store it as data and keep
one code path. A plugin contract is an API you publish to yourself: it needs versioning and the same
conformance tests for every plugin.

## Why structure matters for AI agents

An agent has to read code before it can change it, and every file it reads costs tokens and time.
- N-layered: adding one field to "Create Shipment" means reading about 9 files, and the service and
  repository also hold code for 10 other use cases.
- Clean + VSA: 4 small files in `Features/CreateShipment/` plus the `Shipment` entity.
- The gap grows with the codebase: slices stay the same size while shared services keep growing.
- Use-case names are searchable. The agent finds `CancelShipment` by name instead of guessing which service
  holds the logic, and its diff stays in one folder, which makes review easier.

## Criteria that don't discriminate

Latency, throughput, availability and scalability. They depend on the data model, queries, indexes and
caching, not on whether the code above them is sliced or layered. When someone says a structure is faster,
ask for the mechanism. Keep these out of the table and say so in the ADR.

## Measure before you weight (existing apps)

- **Change locality:** take the last 20 merged feature PRs and count the projects and folders each touched.
- **Change shape:** tag the same PRs as feature-shaped (new use case), field-shaped, integration-shaped or
  per-customer. The dominant shape points at a style: slices, layers, adapters, plugin seam.
- **Rule testability:** for the 3 most recently changed rules, count the setup lines for one new test.
- **Onboarding:** days from start to the first non-trivial PR merged without pairing, for the last hires.
