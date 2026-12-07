---
name: distributed-lock
description: >
  Implement distributed locks in .NET correctly with the DistributedLock library (madelson,
  Medallion.Threading): IDistributedLockProvider registration for Redis and PostgreSQL,
  AcquireLockAsync vs TryAcquireLockAsync, per-resource lock names, single-instance background jobs,
  startup seeding under a lock, HandleLostToken, and the gotchas that break locks in production
  (missing await using, no timeout, PgBouncer, lock loss, stale holders).
  USE FOR: "distributed lock", "lock across instances", "only one instance should run this job",
  "SemaphoreSlim doesn't work with multiple pods", "Redis lock", "Postgres advisory lock",
  "DistributedLock library", "Medallion.Threading", "RedLock in .NET", "prevent duplicate processing
  when scaled out".
  DO NOT USE FOR: in-process locking (lock, SemaphoreSlim, Interlocked), row-level concurrency in one
  database (use optimistic concurrency tokens or SELECT ... FOR UPDATE), job scheduling with
  persistence (use Quartz/TickerQ/Hangfire), or idempotent message consumers (use an inbox/outbox).
---

# Distributed Locking with DistributedLock

`lock` and `SemaphoreSlim` protect one process. As soon as an app runs on 2+ instances, shared work
(calling an external API, running a background job, seeding data) needs a lock stored in a shared system.
Use the DistributedLock library; don't hand-roll `SET NX` or `pg_advisory_lock`. The hard parts it
already solves: extending the lock while you hold it, releasing only your own lock, and detecting loss.

All code in `examples/` is copied from a sample that compiles on .NET 11 RC2 and was run with 2 API
instances against Redis and PostgreSQL in Docker.

## Before you add a lock

Prefer a simpler tool when it fits:
- New value derives from old value (counter, status move) → one `ExecuteUpdateAsync` with a guard in `Where`.
- "Only one X per Y" → a unique index.
- Rare conflicts on a row a human edits → optimistic concurrency token.
- Many workers pulling from a table → `FOR UPDATE SKIP LOCKED`.
- Per-entity ordering in messaging → partition key.

Use a distributed lock when the protected work is slow, has side effects outside the database, or must
run on one instance at a time.

## Packages and registration

One package per backend. All implement `IDistributedLockProvider` (namespace `Medallion.Threading`):

| Backend | Package | Provider |
|---|---|---|
| Redis | `DistributedLock.Redis` | `RedisDistributedSynchronizationProvider(IDatabase)` |
| PostgreSQL | `DistributedLock.Postgres` | `PostgresDistributedSynchronizationProvider(connectionString or DbDataSource)` |
| Others | `DistributedLock.SqlServer`, `.MySql`, `.Azure`, `.ZooKeeper`, `.FileSystem` | same pattern |

Register the provider (and Redis `IConnectionMultiplexer`) as **singletons**. Inject
`IDistributedLockProvider` everywhere so the backend is swappable. See `examples/DependencyInjection.cs`.

```csharp
services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnectionString));
services.AddSingleton<IDistributedLockProvider>(sp =>
    new RedisDistributedSynchronizationProvider(sp.GetRequiredService<IConnectionMultiplexer>().GetDatabase()));

// or
services.AddSingleton<IDistributedLockProvider>(_ =>
    new PostgresDistributedSynchronizationProvider(postgresConnectionString));
```

Backend specifics: `references/redis.md`, `references/postgres.md`.

## Core API

```csharp
// Skip if busy: returns null when the lock is taken after the timeout (TimeSpan.Zero = don't wait)
await using var handle = await lockProvider.TryAcquireLockAsync($"shipments:{number}", TimeSpan.Zero, ct);
if (handle is null)
{
    return Error.Conflict(description: $"Shipment '{number}' is already being dispatched");
}

// Wait your turn: throws TimeoutException after the timeout
await using var handle = await lockProvider.AcquireLockAsync("startup:database-setup", TimeSpan.FromMinutes(1), ct);
```

Rules:
- The lock is held until the handle is disposed. Always `await using`.
- Always pass a timeout to `AcquireLockAsync`. `null` (the default) waits forever.
- Choose by intent: "someone else is doing it, skip" → `TryAcquireLockAsync` + `TimeSpan.Zero`;
  "I must do it after them" → `AcquireLockAsync` + timeout.
- Name locks per resource: `"{resource}:{id}"` (`shipments:10000001`, `jobs:shipment-processing`).
  One global name serializes unrelated work.
- Also available: `TryAcquireAllLocksAsync` / `AcquireAllLocksAsync` (several names at once),
  `IDistributedReaderWriterLockProvider` (Redis, Postgres), `IDistributedSemaphoreProvider` (Redis, not Postgres).

## Patterns

**Per-resource lock in a handler** (`examples/DispatchShipment.cs`): acquire, then load the entity
and re-check its state inside the lock, call the external API, save. 409 when busy.

**One instance runs the job** (`examples/ShipmentProcessingJob.cs`): every replica's `BackgroundService`
tries the same name with `TimeSpan.Zero` each tick; the loser logs "skipped". Create a DI scope per tick.

**Startup seeding** (`examples/StartupDatabaseSetup.cs`): `AcquireLockAsync` with a timeout around
migrate + seed so the second replica waits and then finds the data.

**Lock loss** for long work: link `handle.HandleLostToken` into your cancellation token.

```csharp
using var cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, handle.HandleLostToken);
try
{
    await ProcessBatchAsync(cts.Token);
}
catch (OperationCanceledException) when (handle.HandleLostToken.IsCancellationRequested)
{
    logger.LogWarning("Lost the job lock, stopping the batch");
}
```

## Gotchas

- **Re-check state inside the lock.** The lock stops parallel work. It does not stop the same work
  from running again a second later. Read the entity after acquiring and check its status.
- **The lock is not a correctness guarantee.** A GC pause, a Redis failover, or a dropped connection
  can give two holders. Make the final write conditional (`ExecuteUpdateAsync` with
  `Where(s => s.Status == expected)` and check the affected rows, or an EF concurrency token).
  DistributedLock has no fencing tokens; the database check plays that role.
- **Disposing a lost handle can throw.** With Postgres, releasing after the connection died throws
  `InvalidOperationException: Connection is not open`. Wrap job ticks in try/catch so the
  `BackgroundService` keeps running.
- **`HandleLostToken` costs something.** Reading it starts monitoring (Postgres runs a `pg_sleep`
  query on the lock connection; Redis notices loss only at the next extension). Use it for long work only.
- **Mutual exclusion is not "once per interval".** If instance 1 finishes fast, instance 2 may take the
  lock a second later in the same period. Make the work idempotent (status changes), or use a
  persistent scheduler for "run at 02:00 once".
- **Don't hold a lock across unbounded external calls.** Put a timeout on the HTTP call; every waiter
  queues behind it.
- **PgBouncer transaction pooling breaks session advisory locks.** Use `options => options.UseTransaction(true)`
  or connect directly.
- **Don't create a provider per request** or call `ConnectionMultiplexer.Connect` per lock. Singletons.
- **Single Redis node with replica can lose locks on failover** (async replication). For stronger
  guarantees pass several independent `IDatabase`s to the provider (RedLock). Keep the conditional write anyway.
- **Postgres lock names** longer than 9 ASCII chars are hashed to a 64-bit key by the provider.
  That's fine; don't build your own `PostgresAdvisoryLockKey` unless you share keys with SQL code.
- **EF Core 9+ already prevents concurrent `MigrateAsync`.** The startup lock is for your own seed/setup code.
