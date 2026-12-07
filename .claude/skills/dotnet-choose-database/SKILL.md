---
name: dotnet-choose-database
description: >
  Choose the database for a .NET system: PostgreSQL, SQL Server/Azure SQL, MongoDB/RavenDB,
  Redis/Valkey, Cosmos DB/DynamoDB, Cassandra, SQLite, or a search, vector or time-series engine.
  Interviews first (top queries, cost of stale data, load numbers, who operates it, licenses, exit
  cost), scores options in a decision table, checks licensing traps and restores, keeps one system of
  record that feeds other stores by outbox or CDC (never dual writes), and writes an ADR to
  docs/adr/NNNN-<slug>.md. Includes embed-vs-reference rules for document databases.
  USE FOR: "which database should we use", "PostgreSQL or SQL Server", "SQL or NoSQL", "should we use
  MongoDB", "Cosmos DB vs PostgreSQL", "do we need Redis", "should we add Elasticsearch", "polyglot
  persistence".
  DO NOT USE FOR: system architecture (use dotnet-choose-architecture), EF Core query tuning
  (dotnet-efcore-performance-review), entities and migrations (dotnet-add-entity-and-migration), cache
  types (dotnet-select-caching-type, December pack).
---

# Choose a Database for a .NET System

A decision skill: interview, score, recommend, write an ADR; no code. `examples/` holds one finished ADR.
Licensing and edition limits in `references/engines.md` were checked against vendor pages in Nov 2026.

## Check first

Read the repo before you ask anything:
- `AGENTS.md` / `CLAUDE.md`, then the solution layout.
- What is wired up today: provider packages (`Npgsql.EntityFrameworkCore.PostgreSQL`,
  `Microsoft.EntityFrameworkCore.SqlServer`, `MongoDB.Driver`, `StackExchange.Redis`), connection string
  names, `docker-compose.yml`, an Aspire AppHost, migrations folders.
- Existing decisions: `docs/adr/` (or the repo's ADR folder) and its numbering.

For an existing system, state in 1-2 lines what is there and what a switch would cost: data migration,
rewritten queries and transactions, test containers, backups and runbooks. A database the team already
runs and knows counts in its favor.

## Step 1: Interview in one message

```text
Before I recommend anything, 8 questions. Each one can change the answer.
1. Top 5 queries: what do your main screens and reports read? Relations and ad-hoc reports, a whole
   nested entity by id, key lookups, time-ordered appends, full-text or vector search?
   (Data shape and read pattern rule out most options.)
2. What does a stale or wrong answer cost, per data type (money, stock, listings, reviews)?
   Which writes must succeed or fail together? (Sets consistency and what shares a transaction.)
3. Reads and writes per second now and in 2 years, data size, p99 target. Measured or guessed?
   (Without numbers, "scale" is not a reason.)
4. Is a managed cloud service allowed, and which cloud? Does anyone own backups, failover, restores?
   (No owner means managed only, and fewer engines.)
5. What do you already own and know: SQL Server licenses, an existing database, team experience?
6. Pricing model you can live with: per-core licenses or pay per request/RU? What happens at 2x traffic?
7. Constraints: desktop/mobile/edge/on-prem, data residency, audit and encryption, restore time target.
8. How much lock-in is acceptable: a proprietary API, or portable SQL? (Sets the exit cost.)
```

Rules:
- One batch, no product recommendation in it. Skip what the prompt already answered; quote that answer.
- "Just pick", or nobody can answer (non-interactive run): list the questions anyway, answer each with
  an explicit assumption, then continue. The ADR gets Status `Proposed` and an "Assumptions to confirm"
  list in Context. `Accepted` only after the user confirms.
- Reply order, also in the final answer: questions and assumptions, the decision table, then the
  recommendation with trade-offs and flip conditions, then the ADR path. Never the verdict first.

## Step 2: Start from the default

**Default: one managed PostgreSQL database as the system of record, used with EF Core.** Take SQL Server
or Azure SQL instead when the company already owns the licenses or the team knows it deeply.

One engine covers more than teams expect:

| Need | PostgreSQL | SQL Server / Azure SQL |
|---|---|---|
| Attributes that vary per record | `jsonb` + GIN index; promote hot filters to columns | JSON columns (native `json` type in 2025) |
| Full-text search, facets | `tsvector` + GIN, `pg_trgm` for typos | Full-text search |
| Vector similarity | `pgvector` | `vector` type (2025) |
| Geo | PostGIS | spatial types |
| Time-ordered events | partitioned tables, BRIN index | table partitioning |
| Work queue | `FOR UPDATE SKIP LOCKED` | `READPAST` |

Rules for every extra engine:
- **Redis comes after query fixes.** Add it only when reads are the measured bottleneck and slow queries
  are already fixed (indexes, projections, no N+1). Redis holds rebuildable data only.
- **A second engine needs a measured need it serves a few times better** (roughly 3x or more on the
  number you measured: p99, cost per month, or a feature the first engine lacks), after you tuned the
  first engine for it. 20-50% better is not enough.
- **A second engine is a projection.** Feed it from the system of record through an outbox or change data
  capture (CDC), and make it rebuildable from there. Never write to both in one request.
- **"Add it now so we don't migrate later" is false for projections.** A search index added in year 2 is
  a backfill plus a feed; nothing in the system of record moves. Changing the system of record is the
  expensive move, so spend the care there.
- **Count the ops cost.** Each engine adds backups, restore tests, HA, upgrades, monitoring, driver
  updates and on-call knowledge. With no one owning database operations: managed services only.
  Measuring "a few times better", outbox vs CDC, the 6 pre-commit checks: `references/evaluation.md`.

## Step 3: Score the options in a decision table

```markdown
| Criterion (weight) | Managed PostgreSQL | <current DB, if different> | <proposed option> | <real alternative> |
|---|---|---|---|---|
| Fits the top 5 queries (high) | | | | |
| Consistency for money/stock (high) | | | | |
| Ops load for this team (high: no DBA) | | | | |
| Cost at 2x traffic | | | | |
| Licensing traps | | | | |
| Exit cost | | | | |
| Team knows it | | | | |
```

Rules:
- At least 4 options: PostgreSQL, the current database, the proposed option (a combo like "Mongo +
  Elastic + Redis" is one option), and real alternatives (SQL Server/Azure SQL, Cosmos DB, MongoDB).
- Weights come from the answers. Short cell text ("High: 3 engines to back up"), no fake 7.5/10 scores.
- Name the criteria that don't discriminate here ("all options handle 50 writes/s").

Engine cheat sheet (details and licensing lines in `references/engines.md`):

| Engine | Best at | Falls over when | Cost trap | Exit cost |
|---|---|---|---|---|
| PostgreSQL | Relations + JSON + search + geo in one | Writes outgrow one primary | DBA time or managed premium | Low |
| SQL Server / Azure SQL | T-SQL, built-in HA and security | Per-core licenses before performance | Express size cap; Developer edition not for prod | Medium |
| MongoDB / RavenDB | Nested entity read by id, varying attributes | Joins, reporting, working set > RAM | Atlas tiers; RavenDB free-tier caps | Low (JSON) |
| Cosmos DB / DynamoDB | Key access at any scale, zero ops | Access patterns change | Hot partition; RU/s per region | High |
| Redis / Valkey | Cache, sessions, rate limits, counters | Data you can't lose | License depends on version | None |
| Cassandra | Huge time-ordered write streams, multi-region | A query you didn't design a table for | 3+ nodes plus experts | Medium |
| SQLite | One machine owns its data | A second machine or writer | None | None |

## Step 4: Recommend, with trade-offs and flip conditions

Give the choice per store and data type, what the user gives up, and "this flips if..." with numbers
(`references/consistency.md` for freshness). Triggers are measured symptoms, not engine limits.

| Flip to | Only when (measured, not guessed) |
|---|---|
| MongoDB / RavenDB | Entities are nested and read as a unit, attributes vary per record, the query list is known, little cross-entity reporting. Then load `references/document-modeling.md` |
| Cosmos DB / DynamoDB | Committed to one cloud, serverless, key access with stable patterns, global distribution. Design the partition key first |
| SQLite | Desktop, mobile, edge: one machine owns its data |
| Cassandra | Write rate beyond one tuned primary, narrow time-ordered queries known up front, people to run 3+ nodes |
| Search engine | Relevance, typo tolerance or facets miss the p99 or quality target in PostgreSQL full-text on real data |
| Self-hosted anything | A named person owns backups, failover and timed restore drills |

## Step 5: Write the ADR, then stop

Write `docs/adr/NNNN-<slug>.md` with the next free 4-digit number (create the folder if missing; follow
an existing ADR folder and format if the repo has one). Full template: `references/adr-template.md`.

```markdown
# 0001. Use managed PostgreSQL as the single system of record
**Status:** Proposed | **Date:** YYYY-MM-DD
## Context            (facts with numbers, constraints, Assumptions to confirm)
## Options considered (the decision table + 1-2 lines per option)
## Decision
## Consequences       (### Positive / ### Negative)
## Revisit when       (measurable triggers + a review date)
```

Then stop: no DbContext, provider, migration, compose, AppHost or package changes. Next:
`dotnet-add-entity-and-migration`, `dotnet-efcore-performance-review` before anyone adds a cache,
`dotnet-choose-communication-style` for the outbox feed, or the normal workflow.

## Gotchas Claude gets wrong

1. **Picks MongoDB for "flexible schema" or "scales better".** Shape and query patterns decide. Varying
   attributes fit a `jsonb` column; the schema still exists, it just lives undocumented in code.
2. **Repeats "SQL doesn't scale horizontally".** Read replicas scale reads; Citus, Vitess, Aurora Limitless
   and distributed SQL scale writes. The cost is ops and money. Most apps never outgrow one tuned primary.
3. **Starts with Postgres + MongoDB + Redis + Elasticsearch on day one.** Four engines to back up,
   upgrade, monitor and debug at night, before one measured need.
4. **Dual writes.** Saving to the database and then to the search index or cache in the same request.
   One write fails eventually and the stores drift apart silently. Outbox or CDC.
5. **Redis as the primary store** for carts with money, orders or anything the business can't lose.
   Failover can drop recent writes; there is no point-in-time restore.
6. **Cassandra or DynamoDB for "high write volume" without a number.** Ask for writes per second. A tuned
   PostgreSQL primary takes far more than most apps send.
7. **Ignores licensing.** SQL Server Express caps database size (50 GB in 2025, 10 GB in 2022 and
   earlier); Developer editions are never for production; Redis license depends on the version.
   Also the reverse: MongoDB's SSPL does not stop you using it inside your own SaaS.
8. **Self-hosting for a team with no DBA.** A missed backup or a failed manual failover costs more than
   the managed premium.
9. **Never mentions restores.** A backup never restored is not a backup. Put a timed restore drill in
   the ADR consequences, and a restore time target in Context.
10. **Decides consistency once for the whole system.** Payments and stock need strong, atomic writes;
    review counts and search results can lag. Data that must change together stays in one store.
11. **Models MongoDB like SQL**: references everywhere, joins in C#, or unbounded embedded arrays (16 MB
    document limit). See `references/document-modeling.md`.
12. **Treats a family switch as an EF Core provider swap, or ignores the database the repo already
    uses.** Transactions, query shapes, migrations, test containers, backups and runbooks all change.
13. **Trusts vendor benchmarks.** Average latency or data that fits in RAM proves nothing. Benchmark
    your data and query mix at 2-5x expected peak and read the p99.
14. **Cosmos DB without a partition key design and a 2x cost estimate.** RU/s are billed per region; a
    hot partition throttles and multiplies the bill.

## Files

| File | Covers |
|---|---|
| `references/engines.md` | Each engine family: best at, weak at, choose when, managed options, licensing (checked Nov 2026) |
| `references/evaluation.md` | 6 pre-commit checks, 3 red flags, measuring "a few times better", outbox vs CDC, cost per engine |
| `references/consistency.md` | Freshness models per data type, PACELC, the 4 questions, what must share a transaction |
| `references/document-modeling.md` | Embed vs reference, one-to-few/many/zillions, extended reference, copies, `jsonb` in PostgreSQL |
| `references/adr-template.md` | The ADR sections and what goes in each |
| `examples/0001-postgresql-as-system-of-record.md` | A finished ADR: shipping platform, team of 6, no DBA |
