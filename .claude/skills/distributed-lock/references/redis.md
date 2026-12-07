# DistributedLock: Redis

Package `DistributedLock.Redis` (namespace `Medallion.Threading.Redis`), built on StackExchange.Redis 2.x.

## How the lock works

- The lock is a Redis key with an expiry. Acquire = set-if-not-exists with a unique value; release
  deletes the key only if the value is still yours.
- While you hold the handle, the library extends the expiry in the background.
- If the process crashes, the key expires on its own, so other instances wait at most the expiry.

## Options

Pass options to the provider (they apply to every lock it creates):

```csharp
new RedisDistributedSynchronizationProvider(database, options => options
    .Expiry(TimeSpan.FromSeconds(30))           // default 30s: how long a crashed holder blocks others
    .ExtensionCadence(TimeSpan.FromSeconds(10)) // default 1/3 of expiry
    .MinValidityTime(TimeSpan.FromSeconds(27))  // default 90% of expiry
    .BusyWaitSleepTime(TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(800)));
```

- Shorter expiry = faster recovery after a crash, more extension traffic.
- A process pause longer than the expiry (GC, CPU starvation, debugger) loses the lock silently until
  the next extension attempt. `HandleLostToken` fires at that point, not at the moment the key expired.

## RedLock (multiple independent Redis servers)

```csharp
var databases = new[] { redis1.GetDatabase(), redis2.GetDatabase(), redis3.GetDatabase() };
var provider = new RedisDistributedSynchronizationProvider(databases);
```

- Locks use the RedLock algorithm: acquired when a majority of servers grant it.
- Servers must be independent primaries, not a primary and its replicas.
- Semaphores use only the first database.

## Primitives

- `IDistributedLockProvider`: `CreateLock(name)` / `AcquireLockAsync` / `TryAcquireLockAsync`
- `IDistributedReaderWriterLockProvider`: `AcquireReadLockAsync`, `AcquireWriteLockAsync`
- `IDistributedSemaphoreProvider`: `AcquireSemaphoreAsync(name, maxCount, timeout)` (for example,
  "at most 3 instances call the carrier API at once")

## Gotchas

- Register one `IConnectionMultiplexer` singleton; the provider can also be a singleton.
- A single Redis node with async replication can lose a lock on failover. Pair the lock with a
  conditional database write.
- Keys live in the database you pass to `GetDatabase()`. Use a prefix in lock names if the Redis
  instance is shared between apps (`shipping:shipments:{id}`).
