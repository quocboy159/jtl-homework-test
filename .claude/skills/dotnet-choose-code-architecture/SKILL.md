---
name: dotnet-choose-code-architecture
description: >
  Choose how to structure code inside one .NET app or module: N-layered, classic Clean Architecture,
  lean single-project Vertical Slices, or Clean Architecture + Vertical Slices (Domain and
  Infrastructure projects, one folder per use case). Interviews the team, scores the options in a
  decision table, says when the answer flips, and writes an ADR to docs/adr/NNNN-<slug>.md. Covers
  EF Core DbContext in handlers vs repositories, MediatR vs plain handlers, rich vs anemic entities.
  USE FOR: "Clean Architecture or vertical slices?", "how should we structure this .NET project",
  "should we restructure into Clean Architecture", "is Clean Architecture overkill", "do we need a
  repository for every entity", "should we use MediatR".
  DO NOT USE FOR: monolith vs microservices (use dotnet-choose-architecture), databases
  (dotnet-choose-database), sync vs async (dotnet-choose-communication-style), REST vs GraphQL vs
  gRPC (dotnet-choose-api-style), adding code to an existing structure (dotnet-add-feature).
---

# Choose a Code Architecture for a .NET App

Agents default to "Clean Architecture with 4 projects, a repository per entity and MediatR" because it looks
like best practice. For a small CRUD team that is ceremony. This skill asks the questions that change the
answer, scores the options for this team, and records the choice in an ADR. It writes an ADR, never code.
Positions target .NET 10, EF Core 10, Minimal APIs; layouts match the vertical-slices and modular-monolith templates.

## Check first

Read before asking anything:
- `AGENTS.md` / `CLAUDE.md`, the README and `docs/adr/` (or the repo's ADR folder): earlier decisions, next number.
- The solution layout: `*.sln` / `*.slnx`, project names, the folders of the project that handles requests.
- For an existing app: `git log --stat` on the last 5 feature commits. Count files and projects per feature.

Then name what the repo already is, in one line, before you recommend anything:

| You see | It is |
|---|---|
| `Controllers/`, `Services/`, `Repositories/`, an `I*Repository` per entity | N-layered |
| `Application`, `Domain`, `Infrastructure`, `Presentation`/`WebApi` projects; `Commands/`, `Queries/` | Classic Clean Architecture |
| One web project with `Features/<UseCase>/` folders | Lean Vertical Slices |
| `Domain` + `Infrastructure` projects + a project with `Features/<UseCase>/` | Clean Architecture + Vertical Slices |

Rules:
- If the repo already matches the recommendation, say so: "keep it and write it down" is a valid decision.
  For an existing app, state what switching would cost (`references/mixing-and-migration.md`).
- System shape (single app, modular monolith, microservices) still open: run `dotnet-choose-architecture` first.

## Interview: one message, no recommendation yet

```text
1. New or existing code? If existing: layout, files touched by the last 5 features. (Why: restructuring costs weeks.)
2. How many developers, and which structures do they know (N-layered, Clean, VSA, DDD)? (Why: ceremony per dev.)
3. Mostly CRUD, or real rules (state transitions, pricing, invariants)? Which areas? (Why: rules need one home.)
4. Change arrives as new use cases, new fields, new integrations or per-customer rules? (Why: shape picks style.)
5. Integrations besides the database? Any swapped in 2 years? (Why: only adapter churn pays for ports/adapters.)
6. Prototype, or maintained for years by a growing team? (Why: short-lived code should carry the least structure.)
7. System shape decided: single app, module of a modular monolith, microservice? (Why: decided per deployable.)
8. Safety net: integration tests on a real database, or mocks? (Why: decides if repositories/interfaces pay off.)
```

Rules:
- One message, all questions, no recommendation. Skip a question the repo already answers; say what you read.
- "Just pick", or no way to get answers (non-interactive run): list the questions anyway, answer each with an
  explicit assumption ("Assumption: 3 developers who know N-layered"), then continue. The ADR gets Status
  `Proposed` and an "Assumptions to confirm" list.

## Score the options

Fix the weights (High / Medium / Low) from the answers before you score. Weights set after scoring are a
justification, not a decision. Use words, not 1-10 numbers.

| Criterion | N-layered | Clean (classic, 4 projects) | Lean VSA (1 project) | Clean + VSA |
|---|---|---|---|---|
| Change locality | Poor: ~9 shared files per feature | Poor: spread over 4 projects | Best: one folder | Best: one folder + Domain |
| Onboarding to the structure | Best: everyone knows it | Slow: learning curve | Good | Good |
| Onboarding to the domain | Poor: hunt through services | Good | Good | Best: use cases named as verbs |
| Rules protected and testable | Poor: anemic, rules scattered | Best | Weak: rules sit in handlers | Best: rich Domain project |
| Ceremony per feature | Low | High: interfaces, repositories, DTO hops | Lowest | Low to medium |
| Agent context per change | Highest: fat shared classes | High | Lowest | Low: Domain small enough to load whole |
| Exit cost | Cheap to slices (regrouping) | Moderate | Cheap | Moderate |
| Typical fit | 1-3 devs, CRUD, prototypes | 4-10 devs, rich domain, many integrations | Small CRUD service, prototype | Most new apps, modular monolith modules |

Rules:
- Weight by the answers: rules-heavy areas raise "Rules protected"; 1-3 devs and CRUD raise "Ceremony";
  feature-shaped change raises "Change locality". Rot signals and costs per option: `references/options.md`.
- Name the criteria that don't discriminate: latency, throughput and scalability depend on queries, indexes
  and caching, not folder layout. Add a column only for a real candidate (ports and adapters, a plugin seam).

## Default and when it flips

**Default: Clean Architecture combined with Vertical Slices** (layout: `references/clean-plus-vsa-layout.md`).
- Domain project: rich entities with factory methods and behavior, no public setters, no EF Core or ASP.NET Core.
- Infrastructure project: DbContext, EF Core configurations, migrations, external clients.
- Features: one folder per use case named as a verb (`CreateShipment`) with endpoint, handler, validator, mapping.
- Handlers use the DbContext directly. No repository per entity, no MediatR: the endpoint validates and calls
  a plain handler class.

The answer flips to:
- **Lean VSA (one project)** for a small CRUD service or prototype with 1-3 devs and few rules. DbContext in
  the endpoint is fine. Keep `Entities/`, `Database/` and `Features/` as separate folders so a later split
  moves folders, not logic. Split into Domain + Infrastructure projects when **any** trigger fires:
  1. A business rule (state transition, price calculation, invariant) is needed by 2+ slices.
  2. A second integration besides the database appears, or one integration is used by 3+ slices.
  3. The team grows past 3 developers, or a second team commits to the code.
  4. The prototype gets a production date or a multi-year life.
  5. The app becomes one module of a modular monolith.
- **Keep N-layered** in an existing app with no pain. Move one module only when 2 rot signals fire and its
  change rate is rising: pass-through services, 6-8 files touched per new field, rules leaking into controllers.
- **Full ports and adapters for one module** when 2 of 3 hold: many external integrations, long-lived core
  rules, adapters actually swapped before.
- **A plugin seam** inside a module when variance is per-customer *logic* (not different numbers) and new
  variants keep arriving.

## Recommend: reasoning before the verdict

Reply in this order, also in a non-interactive run. Don't open with "short answer: ...".
1. What the repo already is, in one line (or "new codebase").
2. The questions, each with the user's answer or your stated assumption.
3. The weighted table (short form is fine; the full one goes in the ADR).
4. The recommendation, what it gives up, and "This flips if ..." with measurable conditions.
5. The ADR path, its Status, and the next skill.

## Repositories, MediatR and handler interfaces

State a position on each, with the reason. Teams ask for all three "by default".
- **Repository per entity: no.** `DbSet<T>` is already a repository and `DbContext` a unit of work. A
  repository over EF Core hides `IQueryable`, invites "load all, then filter", and leaves cross-entity queries
  without a home. "We might switch databases" is not a reason: another database family rewrites data access
  anyway; Postgres to SQL Server changes little EF Core code.
- Shared queries go to `IQueryable` extension methods; a specification when filters combine dynamically; a
  repository for a few heavy queries only as a last resort, named in the ADR.
- **MediatR by default: no.** The endpoint validates and calls a plain handler class; cross-cutting concerns
  go to middleware or endpoint filters, and "go to definition" lands on the handler. Newer MediatR versions
  are commercially licensed for larger companies (checked Nov 2026): a second reason, not the first.
- **Handler interfaces: optional.** Keep them if the repo uses them (for example for registration by assembly
  scanning). Don't add one per handler just to mock it; test handlers against a real database.
- An existing app that uses MediatR or repositories consistently keeps them; new features follow the ADR.

## Mix styles per module, never conventions

The choice is per business area. Admin CRUD (carriers, warehouses) can be thin slices with the DbContext in the
endpoint, while shipments and pricing get a rich Domain and handlers that only coordinate: load, call the
entity method, save, map. Write the per-area style into the ADR.
- May vary: how a slice does its work (inline query, handler, domain method, adapter).
- Stays uniform: registration, result and error shape, error-to-HTTP mapping, logging and tracing, test
  frameworks and naming, contract style between modules. Details: `references/mixing-and-migration.md`.

## Write the ADR

Write `docs/adr/NNNN-<slug>.md` with the next free 4-digit number; create the folder if missing. Template:
`references/adr-template.md`. Sample: `examples/0001-code-architecture-clean-plus-vertical-slices.md`.

```markdown
# 0001. Use Clean Architecture with Vertical Slices for the shipping API
## Status
Proposed
## Date
2026-11-11
## Context
## Options considered
## Decision
## Consequences
## Revisit when
```

Rules:
- All 8 sections, always. Context holds facts with numbers and an "Assumptions to confirm" list when you
  assumed answers. Status stays `Proposed` until the user confirms; never `Accepted` on assumptions.
- Options considered: the weighted decision table plus 1-2 lines per option. Consequences: Positive and Negative.
- Decision: the style per area and the positions on repositories, MediatR and handler interfaces. Record
  dissent (the option someone asked for) in their words, with the trigger that would prove them right.
- Revisit when: measurable triggers plus a review date 3-6 months out. A replaced ADR gets only its Status
  line changed to `Superseded by NNNN`.

## Hand off and stop

After the ADR, stop: no projects, folders, packages or code, no moved files. Point to the next step:
`dotnet-add-feature` for the first use case, `dotnet-add-entity-and-migration` for entities,
`dotnet-agents-md-setup` to write the conventions into `AGENTS.md`, or "use your normal workflow".

## Gotchas Claude gets wrong

1. Picks classic Clean Architecture with 4+ projects for a 3-person CRUD app because it is "best practice".
   Clean Architecture is about dependency direction, not project count.
2. Proposes a restructure for a repo that already has Domain + Infrastructure + feature folders.
3. Adds a generic repository and unit of work over EF Core. DbSet is the repository, DbContext the unit of work.
4. Justifies repositories with "we might switch databases" or "we need to mock the database".
5. Adds MediatR by default, then a pipeline behavior for validation the endpoint already does.
6. Builds entity-shaped "slices" (`ShipmentService`, `CarriersFeature`) instead of one folder per use case
   named as a verb (`CreateShipment`, `AssignCarrier`).
7. Copies a business invariant into several slices "to keep them independent". Duplicate mapping, queries
   and DTOs freely; an invariant lives once, in the Domain.
8. Lets a slice call another slice's handler. Slices share through Domain, Infrastructure and the area's
   `Shared/` folder; other modules only through their public contract.
9. Extracts shared code on the second look-alike. Wait for the third occurrence that changed for the same reason.
10. Calls it Clean Architecture while entities are anemic with public setters. Plain entities are fine in
    CRUD-only areas; just don't claim rules are protected there.
11. Uses performance as a criterion. Code structure doesn't change latency; queries and indexes do.
12. Recommends a big-bang restructure of a working app instead of probing one module (layered to slices is
    about 1-2 weeks per module).
13. Puts the verdict before the questions, spreads questions over several messages, or scores 1-10.
14. Writes Status `Accepted` on assumed answers.
15. Puts per-customer differences that are only numbers (discount percentages, rate tables) behind a plugin
    or strategy interface. Numbers are data; a plugin seam is for per-partner logic.
16. Treats lean VSA as "rules go anywhere". A rule needed by 2 slices goes on the entity, even in one project.
17. Creates projects, folders or packages after deciding. The skill stops at the ADR.

## Files

- `references/options.md`: each option, what it buys and costs, rot signals, team fit, how to measure.
- `references/clean-plus-vsa-layout.md`: default layout, lean layout and how to split it, where code goes.
- `references/mixing-and-migration.md`: per-area styles, what stays uniform, migration costs, split teams.
- `references/adr-template.md`: ADR skeleton with rules per section.
- `examples/0001-code-architecture-clean-plus-vertical-slices.md`: sample ADR for a shipping API.
