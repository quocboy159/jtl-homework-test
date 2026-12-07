# docs/architecture.md skeleton

Target: 120 to 200 lines. A reader should get the map in 10 minutes. Sections in this order; drop a
section only when it would say "none" and nothing surprising hides behind that "none".

```markdown
# Architecture: <App name>

> Generated with the dotnet-explain-codebase skill on <date> from commit `<sha>`. Every claim names a
> file. "Measured" means seen while running the app; "Guess" means not proven by code.

## In one paragraph            (3-5 lines: what the app does, hosts, modules, main data store)
## Read and run, in this order (5-8 numbered steps: files to open, then build and run commands)
## Stack                       (table: area | what + version | where)
## Projects and modules        (Mermaid diagram, 2-line legend, project table: project | kind | holds)
## Architecture style          (label + the 2+ signals that prove it, with paths)
## How modules talk            (table: from | to | how | where; sync or async; broker; outbox)
## Data                        (table: DbContext | schema/db | main tables | migrations folder; who migrates, when)
## Configuration and external dependencies  (config keys, connection string names, compose services, external APIs)
## One request end to end      (numbered steps with file paths, status codes; what happens on failure)
## Background work             (hosted services, jobs, consumers, schedules; or "None" + how you checked)
## Tests                       (projects, kind, Docker needed, command, result and time if run)
## Glossary                    (table: term | meaning in code | where)
## Things that surprise newcomers  (facts that break expectations, each with a path; no advice)
## Questions I could not answer from code  (numbered, each says what was checked)
```

## Line budget

| Section | Lines |
|---|---|
| Header, one paragraph, read-and-run | 15 to 20 |
| Stack | 8 to 14 |
| Diagram + project table | 40 to 60 |
| Style, how modules talk, data, config | 30 to 45 |
| Request trace | 10 to 15 |
| Background, tests | 6 to 10 |
| Glossary | 8 to 15 |
| Surprises, questions | 10 to 20 |

Over 200: shorten the project table (group `.Domain`/`.Infrastructure` rows), keep the diagram at
module level, move per-module detail to `docs/modules/<module>.md`.

## Evidence rules

- Every row and bullet names a file (repo-relative path) or a command and its output.
- Three kinds of claims, marked differently:
  - Read in code: no marker, the path is the proof.
  - Measured: "Measured:" plus what you ran (build output, a request and its status code).
  - Guess: "Guess:" at the start, plus what would confirm it. Guesses go in "Questions" when they matter.
- Versions come from `dotnet package list` or `Directory.Packages.props`, never from memory.
- Write names as they appear in code (`ShipmentsDbContext`, `IStockModuleApi`), in backticks.
- "Things that surprise newcomers" states facts, not fixes. Quality findings belong to a review.

## Good vs bad lines

| Bad | Good |
|---|---|
| "Uses Clean Architecture." | "Layered: `Orders.Api` -> `Orders.Application` -> `Orders.Domain`; `Orders.Infrastructure` implements `IOrderRepository` (`Orders.Application/Abstractions/IOrderRepository.cs`)." |
| "Modules communicate via events." | "Shipments publishes `ShipmentCreatedEvent` in-process; 2 handlers run inside the HTTP request (`Events/EventPublisher.cs`). No broker." |
| "Connection string: Server=db;User Id=sa;Password=..." | "Connection string name `Postgres`, read in `*/Infrastructure/DependencyInjection.cs`." |
| "Probably uses Redis for caching." | "Guess: Redis in `docker-compose.yml` but no `AddStackExchangeRedisCache` or `IConnectionMultiplexer` in code. Question 3." |
| "Well-structured and follows best practices." | (cut: opinion, no path) |

## Updating an existing docs/architecture.md

- Read it first. Keep sections the owner wrote by hand (ADRs, decisions, history) word for word.
- Re-run the inventory and diff: new or removed projects, packages with a new major version, new
  DbContexts, new hosts, renamed modules. Change only those lines and update the header date and commit.
- A claim in the old doc that the code now contradicts: fix it and list it in your answer.
- Never delete the "Questions" section items that were answered; move the answer into the doc.
