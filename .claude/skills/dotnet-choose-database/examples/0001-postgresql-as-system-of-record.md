# 0001. Use managed PostgreSQL as the single system of record

**Status:** Proposed
**Date:** 2026-11-11

## Context

- A shipping platform: customers place orders, the warehouse reserves stock, shipments are booked with
  carriers, and carriers push tracking events back. One ASP.NET Core API (.NET 10, EF Core 10), already
  wired to PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL` and an Aspire AppHost.
- Top queries:
  1. Shipment details by number, with items and the last 5 tracking events (most traffic).
  2. Shipments by customer, status and date range, paged (support and customer portal).
  3. Stock per product and warehouse, checked and reserved when an order is placed.
  4. Tracking history of one shipment, newest first.
  5. Monthly carrier reports: on-time rate, cost per carrier, joined across shipments and carriers.
- Load (estimates from the current pilot, not measured at scale): 40 reads/s and 5 writes/s at peak
  today, about 4x in 2 years. Tracking events: about 2 million per month. Data: 15 GB in 2 years.
  p99 target 200 ms for queries 1-3.
- Consistency: order placement, stock reservation and the payment state must succeed or fail together.
  Tracking events and carrier ratings may lag by seconds.
- Varying data: each carrier needs its own fields (customs codes, hazardous goods class, pickup slots).
  12 carriers today, new ones every quarter.
- Team: 6 developers, no one owns database operations, everything runs on Azure. No SQL Server licenses.
- Proposal on the table: a teammate suggested Cosmos DB for tracking events "because it scales" and
  Redis in front of shipment details.

### Assumptions to confirm

- The 2-year growth estimate (4x) is close enough; nobody expects 100x.
- A restore time target of 1 hour is acceptable.
- Data stays in one Azure region (EU).
- Carrier reports can run on the primary at night, or on a read replica.

## Options considered

| Criterion (weight) | Managed PostgreSQL only | Azure SQL Database | PostgreSQL + Cosmos DB for tracking | Cosmos DB for everything |
|---|---|---|---|---|
| Fits top queries (high) | All 5, joins for reports | All 5 | Yes, but query 1 now reads two stores | 1 and 4 well; 2 and 5 need cross-partition queries or a second store |
| Atomic order + stock + payment (high) | One transaction | One transaction | One transaction (tracking is separate) | Only within one partition |
| Ops load, no DBA (high) | 1 managed engine | 1 managed engine | 2 engines, 2 backup and restore plans | 1 managed engine |
| Varying carrier fields | `jsonb` + GIN index | JSON columns | `jsonb` | Native documents |
| Cost at 2x traffic | Bigger instance tier | Bigger tier; licensing built into the price | Plus RU/s for tracking | RU/s grow with every request |
| Exit cost | Low (standard SQL) | Medium (T-SQL) | Medium | High (proprietary API) |
| Team knows it | Yes, already wired | Partly | Partly | No |

- **Managed PostgreSQL only:** covers every query, keeps the order invariants in one transaction, and
  the repo already uses it.
- **Azure SQL Database:** a sound engine, but no owned licenses and no feature this system needs that
  PostgreSQL lacks; switching costs migrations and tests for no gain.
- **PostgreSQL + Cosmos DB for tracking:** 2 million events a month is about 1 write per second on
  average. One partitioned PostgreSQL table handles that easily. The second engine adds a second
  backup, restore and monitoring plan for a load nobody measured as a problem.
- **Cosmos DB for everything:** strong for key reads, weak for queries 2 and 5, and the order invariants
  would depend on partition design. Highest lock-in.
- Doesn't discriminate here: raw throughput. All four handle the estimated load.

## Decision

- **System of record: Azure Database for PostgreSQL (flexible server), managed**, for orders, stock,
  payments state, shipments, carriers and tracking events. Accessed with EF Core.
- Carrier-specific fields go in a `jsonb` column with a GIN index; the 2-3 fields used in filters become
  real columns.
- Tracking events go in their own table, partitioned by month, indexed by (shipment id, occurred at desc).
  The shipment details query reads the last 5 with a `LIMIT`.
- **Not added now:** Redis and Cosmos DB. Slow reads are first fixed with indexes and query changes.
- Any future projection (cache, search index, analytics store) is fed from PostgreSQL through the
  transactional outbox or CDC and can be rebuilt from it. No dual writes.

## Consequences

### Positive

- One engine to back up, monitor, upgrade and debug; no DBA needed for patching, backups and failover.
- Order placement, stock reservation and payment state stay in one ACID transaction.
- Carrier reports are plain SQL joins; no second store for reporting.
- Low exit cost: standard SQL, `pg_dump`, any cloud.

### Negative

- Writes are limited to one primary. Fine at the estimated load; it is the first limit we would hit.
- The `jsonb` carrier fields need discipline: a documented shape per carrier and validation in code.
- The team owns query performance: index reviews when a new query appears, slow-query checks monthly.
- A restore drill is now our job: restore to a new server once a quarter and time it against the
  1-hour target.

## Revisit when

- Shipment details p99 > 200 ms at peak after index and query fixes -> add a cache in front of shipment
  details (data stays rebuildable from PostgreSQL).
- Primary CPU > 70% or write p99 > 50 ms at peak, driven by writes, after index and query tuning ->
  scale up the tier, then evaluate partitioning further, then a second store fed by the outbox.
- A customer-facing full-text search over shipments misses its p99 or relevance target in PostgreSQL
  full-text search -> evaluate a search engine as a projection.
- A second Azure region with local writes becomes a requirement -> re-run this decision.
- Review date: 2027-05-11.
