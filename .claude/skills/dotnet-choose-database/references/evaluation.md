# Evaluating a database before you commit

Load this before you recommend a second engine, a switch away from the current database, or anything
self-hosted. Evaluating a database is a risk assessment: what happens to the data, the team and
production when the engine misbehaves under your workload.

## One system of record per fact

- Every fact has exactly one authoritative home. Every other copy (search index, cache, read model,
  analytics store) is a projection you can delete and rebuild from it.
- Data that must change together (an order, its payment state and the stock reservation) lives in the
  same store, so one transaction covers it.
- Write it down in the ADR: "System of record for X: Y. Projections: Z, fed by outbox/CDC."

## Never dual-write

A dual write is one request that writes to two stores without a shared transaction:

```text
save order to PostgreSQL      -> ok
index order in Elasticsearch  -> timeout (or the process restarts here)
=> the stores now disagree, and nothing tells you
```

Feed every other store from the system of record instead:

| Approach | How it works | Pick it when |
|---|---|---|
| Transactional outbox | The handler writes the change and an outbox row in one transaction; a background publisher reads the outbox and updates the projection or publishes a message; consumers are idempotent | Default for .NET apps; you control what goes out and when |
| Change data capture (CDC) | A connector reads the database log (PostgreSQL logical replication, SQL Server CDC, MongoDB change streams, Cosmos DB change feed) and streams every change | Many tables to mirror, or you can't touch the write path. More infrastructure to run |
| Rebuild job | A job re-reads the system of record and rewrites the projection | Always have one: for backfills, schema changes in the projection and recovery |

The communication side (outbox and idempotent consumers on every async edge) is covered by
`dotnet-choose-communication-style`.

## The bar for a second engine: "a few times better" on a measured need

1. Name the need as a number: "listing search p99 under 150 ms at 300 searches/s with typo tolerance",
   not "search should be fast".
2. Tune the current engine first: indexes, query fixes, a projection table, a read replica, then a cache.
   Measure again.
3. Benchmark the candidate on the same data and query mix (check 2 below).
4. Add the engine only when it is a few times better on that number (roughly 3x or more: p99, cost per
   month at the target load), or when it delivers a capability the current engine lacks (relevance
   tuning, synonyms, global multi-region writes). 20-50% better does not pay for a new engine.
5. Price the ops cost (table below) against the gain, and write both into the ADR.

## The ops cost of every engine

| Work | Per engine, every year |
|---|---|
| Backups and timed restore drills | Configure, verify, drill once a quarter |
| High availability | Replicas, failover tests |
| Upgrades | Engine versions, driver and client library updates, breaking changes |
| Monitoring | Dashboards, alerts, slow-query tooling |
| Security | Network rules, identities, secrets rotation, encryption settings |
| People | Someone on call who can debug it at night; a second person when they leave |
| Local dev and tests | Containers in compose/Aspire, Testcontainers, seed data |

Managed services remove patching, backups, failover and hardware. Schema, indexes, query performance,
capacity, connection limits and the bill stay yours.

## 6 checks before you commit (stop at the first that fails)

1. **Workload fit.** Write down the access patterns, consistency needs and the scale in 2 years. If the
   current database with a better index or a cache in front handles that, stop here.
2. **Benchmark your data and your queries.** Production-shaped data at production volume, the real
   query mix, at 2-5x the expected peak. Read the p99, not the average. Include writes under concurrent
   reads; many stores shine on read-only benchmarks and fall over under mixed load.
3. **Break it on purpose.** Kill a node during writes: clean failover or silent loss? Then run a full
   backup and a full restore, and time the restore against the restore time target.
4. **Operational maturity.** Rolling upgrades or downtime? What does the built-in observability show?
   How long would it take to find the slow query during an incident?
5. **Ecosystem and team.** Is the .NET driver first-class and current? Can you hire for it? Will more
   than one person on the team own it?
6. **Exit cost.** Estimate the migration out before you migrate in. Standard SQL and JSON export are
   cheap to leave; a proprietary API means a rewrite of the data access layer.

## 3 red flags that cancel the above

- Marketing that says the engine handles every workload equally well. Every engine has trade-offs;
  universal claims mean they're hidden.
- Benchmarks with only average latency, or a dataset that fits in RAM.
- The team is excited by the technology rather than blocked by a measured problem.

Default to boring technology. Well-known engines have failure modes documented by years of other
people's incidents.

## Restores

- A backup that was never restored is not a backup.
- Put a restore time target in the ADR Context and a timed restore drill in Consequences.
- Managed services give point-in-time restore within a retention window. Know the window and test it.
- Redis has snapshots, not point-in-time restore: never the only copy.

## Switching an existing system

A database family switch is not an EF Core provider swap. List what changes before recommending it:

- Data migration and a cut-over plan (dual-run period, read comparison, rollback).
- Queries: joins become embedded documents or second queries; reports move to another store.
- Transactions: boundaries change; some invariants move into code.
- Migrations tooling, Testcontainers images, seed data, local compose/Aspire resources.
- Backups, monitoring, runbooks and on-call knowledge.

If the current engine can meet the need after tuning, keeping it is usually the cheaper answer.
