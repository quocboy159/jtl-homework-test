# Error handling and dead letters

WolverineFx 6.64.0, RabbitMQ listeners in Inline mode, no message storage. "Measured" = checked with a
handler that throws, against a RabbitMQ 3 container (Nov 2026).

## Measured defaults

| Situation | What happened |
|---|---|
| Handler throws, no matching rule | 1 attempt, then the dead letter queue |
| `RetryWithCooldown(50ms, 250ms, 1s).Then.MoveToErrorQueue()` | 4 attempts, then the dead letter queue |
| Body can't be deserialized | Straight to the dead letter queue, no retries |
| Interop listener without `DefaultIncomingMessage<T>()` | Every message to the dead letter queue ("The envelope has no Message or MessageType name") |
| Code generation fails (service location not allowed) | First message to the dead letter queue; later ones fail with "Frame chain is being re-arranged" |
| `ScheduleRetry(4s, 4s)`, handler succeeds on attempt 3 | Retried in process; the RabbitMQ delivery stayed unacked for 23 s+ after success |

Note the difference from MassTransit: there is no implicit retry. Every retry is a rule you write.

## Global rules

```csharp
opts.Policies.OnException<NpgsqlException>(ex => ex.IsTransient)
    .OrInner<NpgsqlException>(ex => ex.IsTransient)     // EF Core wraps it in DbUpdateException
    .Or<TimeoutException>()
    .RetryWithCooldown(100.Milliseconds(), 1.Seconds(), 5.Seconds())
    .Then.MoveToErrorQueue();

opts.Policies.OnException<ExternalApiThrottledException>()
    .PauseThenRequeue(30.Seconds());                     // waits, then puts it back on the queue

opts.Policies.OnException<UnsupportedLegacyMessageException>()
    .Discard();                                          // known poison you never want to see again
```

- Filters: `OnException<T>()`, `OnException<T>(predicate)`, `.Or<T>()`, `.OrInner<T>()`. Keep the rules
  disjoint so their order doesn't matter.
- Actions: `RetryTimes(n)` (no pause), `RetryWithCooldown(...)` (pause on the listener thread),
  `Requeue(maxAttempts)` (back of the queue), `PauseThenRequeue(delay)`, `ScheduleRetry(...)`,
  `MoveToErrorQueue()`, `Discard()`. Chain with `.Then`.
- Keep cooldowns short (seconds). With one inline listener the whole queue waits during a cooldown.
- `ScheduleRetry` and `ScheduleRetryIndefinitely` are meant for setups with message storage. Without it,
  use `RetryWithCooldown` or `Requeue`.
- `Discard()` only for messages you can name and have decided to drop. Log it.
- A circuit breaker per listener exists (`.CircuitBreaker(cb => ...)` on the listener) for a dependency that
  is down for minutes: it pauses the listener instead of burning attempts.

## Per handler

```csharp
public sealed class ShipmentCreatedHandler(...)
{
    public static void Configure(HandlerChain chain)
    {
        chain.OnException<NpgsqlException>(ex => ex.IsTransient)
            .RetryWithCooldown(100.Milliseconds(), 1.Seconds())
            .Then.MoveToErrorQueue();
    }

    public async Task HandleAsync(ShipmentCreatedEvent message, CancellationToken ct) { ... }
}
```

Attributes exist too (`[RetryNow(typeof(SqlException), 50, 100)]`, `[MaximumAttempts(2)]`,
`[MoveToErrorQueueOn(typeof(...))]`). Pick one style per application; the docs advise against mixing.

## What not to retry

- Business outcomes: insufficient stock, unknown product, validation errors. Return them from the use
  case, log, acknowledge. Retrying fills the dead letter queue with messages that can never succeed.
- Bugs: `NullReferenceException`, `InvalidOperationException`, mapping errors. Dead-letter on the first
  failure (the default), fix, replay.
- Unique violations from duplicate delivery: catch them in the use case and treat them as "already done".

## Dead letter queues

```csharp
// Per listener (recommended): one place to look per flow
opts.ListenToRabbitQueue("stock-service.shipment-created", ...)
    .DeadLetterQueueing(new DeadLetterQueue("stock-service.shipment-created.errors"));

// Whole transport: rename the shared one, or make it friendly to other tools
opts.UseRabbitMq(uri).CustomizeDeadLetterQueueing(new DeadLetterQueue("errors", DeadLetterQueueMode.InteropFriendly));
```

- Default: native RabbitMQ dead lettering. Every queue Wolverine declares gets `x-dead-letter-exchange`;
  the shared default target is `wolverine-dead-letter-queue`.
- Modes: `Native` (default), `InteropFriendly` (opts out of the native queue argument so Wolverine's
  declarations don't clash with queues other tools own; the docs use it next to MassTransit and NServiceBus),
  `WolverineStorage` (needs message storage, out of scope).
- `DisableDeadLetterQueueing()` exists per listener and per transport. Don't: failed messages then vanish.
- Metrics: the counter `wolverine-dead-letter-queue` (meter `Wolverine:<application assembly>`). Alert on it.

## Looking at and replaying dead letters

- Look: RabbitMQ management UI, queue `...errors`, "Get messages" (requeue on). Measured in Native mode:
  the headers say where and why (`x-first-death-queue`, `x-first-death-reason = rejected`, plus Wolverine's
  `source`, `sent-at`, `conversation-id`), not the exception. The exception is in the Error log line
  "Envelope ... was moved to the error queue". Keep logs and dead letters correlated by message id.
  In `InteropFriendly` mode Wolverine moves the message itself and adds `exception-type`, `exception-message`,
  `exception-stack` and `original-destination` headers (measured).
- Replay after the fix: a shovel (management UI "Move messages", or `rabbitmqctl set_parameter shovel ...`)
  from the error queue to the listener's queue, or publish again from the source. The handler must be
  idempotent before you replay.
- Don't build a custom replay endpoint before you need one.
