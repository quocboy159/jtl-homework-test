# DistributedLock: PostgreSQL

Package `DistributedLock.Postgres` (namespace `Medallion.Threading.Postgres`), built on Npgsql.
Uses PostgreSQL advisory locks: locks on a 64-bit number whose meaning your app decides.

## How the lock works

- A session advisory lock belongs to a database connection. The library keeps a connection open
  while you hold the handle and releases the lock when the handle is disposed.
- If the process crashes or the connection drops, Postgres releases the lock immediately. There is no
  expiry to wait for.
- Multiplexing is on by default: one open connection can hold several locks, so holding many locks
  doesn't cost one pooled connection each.

## Registration

```csharp
// connection string
new PostgresDistributedSynchronizationProvider(connectionString);

// or an NpgsqlDataSource (DbDataSource)
new PostgresDistributedSynchronizationProvider(dataSource);
```

## Options

```csharp
new PostgresDistributedSynchronizationProvider(connectionString, options => options
    .KeepaliveCadence(TimeSpan.FromMinutes(5)) // run a no-op query so idle-connection killers don't drop the lock
    .UseMultiplexing(true)                     // default true
    .UseTransaction(false));                   // true = transaction-scoped locks (needed for PgBouncer transaction mode)
```

`UseTransaction(true)` is incompatible with multiplexing.

## Lock keys

- `IDistributedLockProvider.CreateLock(string name)` turns names into keys for you. Names of 9 or fewer
  ASCII characters map to collision-free keys; longer names are hashed to 64 bits.
- Build a `PostgresAdvisoryLockKey(long)` or `PostgresAdvisoryLockKey(int, int)` yourself only when SQL
  code outside .NET must take the same lock (`pg_advisory_lock(key)`).
- Inspect held locks: `SELECT * FROM pg_locks WHERE locktype = 'advisory';`

## Primitives

- `IDistributedLockProvider` and `IDistributedReaderWriterLockProvider`.
- No `IDistributedSemaphoreProvider` for Postgres. Use Redis or another backend for semaphores.
- `PostgresDistributedLock.AcquireWithTransactionAsync(key, transaction, ...)` takes a lock inside your
  own transaction, released on commit or rollback.

## Gotchas

- PgBouncer in transaction pooling mode breaks session advisory locks: the session moves between server
  connections. Use `UseTransaction(true)` or connect to Postgres directly for locking.
- Reading `HandleLostToken` makes the library run a monitoring query (`pg_sleep`) on the lock connection.
- After the lock connection dies, disposing the handle throws `InvalidOperationException: Connection is
  not open`. Catch exceptions around job ticks.
- Lock connections count against `max_connections`. With multiplexing this is usually a handful per instance.
