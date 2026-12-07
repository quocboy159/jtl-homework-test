# Database engines: what each one is for

Load this when you fill the decision table. Each family: best at, weak at, choose when, avoid when,
how to run it, and one licensing line. Licensing lines were checked against vendor pages in Nov 2026;
re-check them before an ADR that depends on them. Prices are left out on purpose: they change too often.

Before any product: the shape of the data and the read pattern rule out most of this list. Scale rarely
decides it.

## PostgreSQL (and MySQL / MariaDB)

The default for most .NET systems. A relational engine that also stores JSON documents, runs full-text
search and handles geo queries, so most projects never need a second engine.

- **Best at:** mixed workloads: joins, ad-hoc reports, `jsonb` documents, full-text search, geo.
- **Weak at:** one write primary. Replicas scale reads; scaling writes means partitioning, sharding
  (Citus) or a distributed SQL engine. Self-managed failover needs extra tooling.
- **Choose when:** a line-of-business app with relationships, reports that are not known up front, and
  no measured reason to do anything else.
- **Avoid when:** write volume already exceeds one tuned primary (measured), or the app runs on one
  device with no server (SQLite).
- **Run it:** managed by default (Azure Database for PostgreSQL, Amazon RDS or Aurora, Google Cloud SQL).
  Check the provider's extension allow-list before you plan on `pgvector`, PostGIS, `pg_trgm` or
  TimescaleDB.
- **.NET:** `Npgsql.EntityFrameworkCore.PostgreSQL`; a `jsonb` column maps with EF Core's `ToJson()`
  for typed shapes, or to `JsonDocument` for free-form attribute bags.
- **Licensing (checked Nov 2026):** PostgreSQL License, free for any use. MySQL is GPLv2 or commercial;
  you need the commercial license to bundle it in closed-source software you distribute.

MySQL and MariaDB do simple, high-read workloads on a well-indexed schema well. They lag PostgreSQL on
richer types and JSON. Pick them only when the team already runs them.

### How far one PostgreSQL goes

| Need | Inside PostgreSQL | Move out when (measured) |
|---|---|---|
| Attributes that vary per record | `jsonb` column + GIN index; real columns for the 3-5 hottest filters | Documents need their own scaling and indexes at a size one primary can't hold |
| Product or listing search | `tsvector` + GIN, `pg_trgm` for typos, facets with `GROUP BY` on indexed columns | Relevance tuning, synonyms, typo tolerance or facet counts miss the quality or p99 target on real data |
| Similarity search | `pgvector` with an HNSW index | Vector count or recall/latency target beyond what the instance holds |
| Geo | PostGIS | Rarely |
| Metrics and events | Partitioned tables by time, BRIN indexes, drop old partitions | Ingest rate beyond one primary, or heavy time-bucket rollups |
| Background work queue | `FOR UPDATE SKIP LOCKED` | You need fan-out to many consumers (use a broker) |

## SQL Server / Azure SQL (and Oracle)

Same relational model. What the license buys is the vendor relationship: support, a deep security
suite, built-in high availability and first-class .NET tooling.

- **Best at:** complex T-SQL, analytics next to transactions, built-in HA and auditing.
- **Weak at:** per-core licensing makes scale-out expensive; the best features sit in Enterprise.
- **Choose when:** the company already owns the licenses, or compliance expects a vendor contract.
- **Avoid when:** nobody owns licenses and cost matters; the license bill arrives before performance limits.
- **Run it:** Azure SQL Database or Managed Instance on Azure, or licensed VMs.
- **Licensing (checked Nov 2026):** SQL Server 2025 Express is free but capped at 50 GB per database,
  1,410 MB buffer pool and the lesser of 1 socket or 4 cores (SQL Server 2022 Express: 10 GB);
  Enterprise Developer and Standard Developer editions are licensed for development and test only, never
  production; Standard gets basic availability groups (2 replicas, 1 database), full Always On is Enterprise.
- **Oracle:** pick it only when the company already runs it. The free edition is a development tool,
  not a production database.

## SQLite

A full relational engine inside your process, stored in one file. No server, no port, nothing to run.

- **Best at:** local reads with zero network latency; desktop, mobile, edge, embedded, test suites.
- **Weak at:** one machine only; many concurrent writers slow down; no users, roles or replication.
- **Choose when:** the app runs on one machine and owns its data.
- **Avoid when:** a second machine or a second app instance needs the same data.
- **Licensing (checked Nov 2026):** public domain.

## Document databases: MongoDB and RavenDB

An entity is one nested document read by id. No joins needed when the read pattern really is "load
this whole thing".

- **Best at:** nested entities read as a unit; attributes that vary per record (a multi-category
  catalog); high write volume by key; designed-in sharding.
- **Weak at:** joins (limited, or in your code), ad-hoc reporting (analytics usually move elsewhere),
  working sets larger than RAM. Without discipline, a flexible schema becomes an undocumented one.
- **Choose when:** the top queries are known and each one reads one document; little cross-entity
  reporting.
- **Avoid when:** money, stock and orders must change together across entities and reports are ad hoc.
  Multi-document ACID transactions exist (MongoDB 4.0+, RavenDB by default), but the model gives up the
  joins and reports a relational schema gets for free.
- **Run it:** MongoDB Atlas (or the cloud's MongoDB-compatible service), RavenDB Cloud. Self-hosted
  MongoDB needs a replica set for transactions.
- **Modeling:** `references/document-modeling.md`.
- **Licensing (checked Nov 2026):** MongoDB Community is SSPL; its copyleft applies only when you offer
  MongoDB itself as a service, not when your own SaaS uses it. RavenDB Community is free and allowed for
  commercial use, capped at 3 nodes, 3 cores and 6 GB RAM, renewed yearly.

## Key-value and in-memory: Redis / Valkey

All data in RAM, sub-millisecond reads by key.

- **Best at:** cache, shared sessions, rate limits, counters, leaderboards, short-lived locks.
- **Weak at:** the dataset must fit in RAM; durability is snapshots plus an append log, no point-in-time
  restore; failover can lose the latest writes.
- **Choose when:** reads are the measured bottleneck after slow queries are fixed, or you need shared
  sessions or counters across instances. Losing all of it must be survivable.
- **Avoid when:** the data is the only copy of anything the business can't lose.
- **Run it:** the cloud's managed Redis offering. Which cache API to use in .NET (`HybridCache`,
  `IDistributedCache`, output cache): `dotnet-select-caching-type` (December pack).
- **Licensing (checked Nov 2026):** Redis 7.2 and earlier BSD-3-Clause; 7.4.x RSALv2 or SSPLv1; 8.0 and
  later RSALv2, SSPLv1 or AGPLv3. Valkey (the Linux Foundation fork) is BSD-3-Clause.

## Wide-column: Cassandra

Built for a huge stream of writes across many machines, with no primary node.

- **Best at:** very high time-ordered write rates; multi-region writes without a leader.
- **Weak at:** one table per query; a question you did not design a table for is effectively
  unavailable. Hard to debug, rare expertise, 3-node minimum.
- **Choose when:** the measured write rate exceeds one tuned primary, queries are narrow and known up
  front, and people on the team can run it.
- **Avoid when:** nobody has measured the write rate. Most teams that reach for it don't need it.
- **Licensing (checked Nov 2026):** Apache License 2.0.

## Cloud-native NoSQL: Cosmos DB and DynamoDB

Fully managed, pay for throughput and storage, single-digit millisecond reads by key at almost any
scale.

- **Best at:** key access with stable patterns, zero ops, turnkey multi-region replication.
- **Weak at:** access patterns must be designed up front; changing them is expensive. A bad partition
  key creates a hot partition that throttles and multiplies the bill. Deepest lock-in on this list.
- **Choose when:** committed to one cloud, serverless, key access, stable patterns, global reach.
- **Avoid when:** the queries are still changing, you need ad-hoc reports, or nobody estimated the bill
  at 2x traffic.
- **Cost model (checked Nov 2026):** Cosmos DB bills Request Units per second per region (provisioned,
  autoscale or serverless); DynamoDB bills per request or provisioned capacity. Both bill restores and
  extra regions.

## Specialized engines

Each is better at its job than a general engine. Each is also one more engine to back up, monitor,
upgrade and staff. Treat every one as a projection fed from the system of record.

| Family | Examples | Try first in the main engine | Add it when (measured) |
|---|---|---|---|
| Search | Elasticsearch, OpenSearch, Azure AI Search | PostgreSQL full-text + `pg_trgm`; SQL Server full-text | Relevance, synonyms, typo tolerance, facet counts or p99 miss the target on real data |
| Vector | pgvector, SQL Server 2025 `vector`, Qdrant, Pinecone | `pgvector` / `vector` | Vector count, recall or latency beyond one instance |
| Time-series | TimescaleDB, InfluxDB | Partitioned tables + BRIN | Ingest rate or rollups beyond one primary |
| Graph | Neo4j | Recursive CTEs | Deep traversals ("bought this, also bought") that joins can't serve in time |

## Comparison tables

### High availability and restore

| Engine | High availability | Restore |
|---|---|---|
| PostgreSQL | Streaming replicas; failover tooling needed when self-hosted | WAL archiving gives point-in-time restore (managed: built in) |
| SQL Server | Always On (full: Enterprise; basic: Standard) | Full + log backups, point-in-time to the second |
| SQLite | None | Copy the file |
| MongoDB | Replica sets with automatic election | Atlas: continuous point-in-time; self-hosted: manual |
| RavenDB | Multi-master cluster | Built-in backup and point-in-time restore |
| Redis | Sentinel or Cluster; failover can lose writes | Snapshots and append log only: treat as rebuildable |
| Cassandra | No leader; survives node loss | Snapshot + commit log; manual restore |
| Cosmos DB / DynamoDB | Multi-zone by default, multi-region on demand | Point-in-time restore, billed |

### Exit cost and hiring

| Engine | Exit cost | Talent |
|---|---|---|
| PostgreSQL, MySQL | Low: standard SQL, dump and restore | Everywhere |
| SQL Server | Medium: T-SQL dialect | Everywhere in .NET |
| Oracle | High: PL/SQL rewrite | Rare and expensive |
| MongoDB | Low: JSON export, but queries are rewritten | Widely available |
| RavenDB | Medium | Rare |
| Redis | None: it's a cache | Widely available |
| Cassandra | Medium: CQL is portable | Rare |
| Cosmos DB / DynamoDB | High: proprietary API and data model | Rare outside that cloud |
