# Testing consumers and the message flow

Measured with MassTransit 8.5.12, xUnit 2.9.3, Testcontainers 4.16.0 (Nov 12, 2026). The tests in
`examples/ConsumerTests.cs` pass against RabbitMQ and PostgreSQL containers.

## What to test where

| Layer | How | Proves |
|---|---|---|
| Business logic of the consumer | Call the handler through DI (or `new`) with a real database | Outcomes, idempotency, guarded updates |
| Wiring | Publish through the bus, poll the database or the harness with a timeout | Contract identity, queue names, serialization, retry, no fault |
| Whole flow | Publish the first event, assert the final state in the second service | The two consumers agree on the contract |

Minimum set for a new flow: the failure event is published (filtered by id), the receiver changes
state, the same message twice changes nothing and faults nothing, a "nothing to do" message is acked,
and a duplicate after success publishes nothing.

## Test harness on the real transport

```csharp
services.AddMassTransitTestHarness(bus =>
{
    bus.SetKebabCaseEndpointNameFormatter();
    bus.AddConsumer<ShipmentCreatedConsumer>().Endpoint(e => e.InstanceId = "stock-service");
    bus.AddConfigureEndpointsCallback((_, _, endpoint) => endpoint.UseMessageRetry(MessagingRegistration.ConfigureRetry));
    bus.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(new Uri(rabbitContainer.GetConnectionString()));
        cfg.ConfigureEndpoints(context);
    });
});
var harness = provider.GetRequiredService<ITestHarness>();
await harness.Start();
```

Measured behavior:
- `AddMassTransitTestHarness()` with no transport, called after the app's `AddMassTransit(...UsingRabbitMq...)`
  (for example in `ConfigureTestServices`), does not throw. It swaps the transport for in-memory
  (`loopback://`) and keeps the app's consumers. Fast, but queue names, exchange bindings and the
  serializer on the wire are no longer tested. Pass `UsingRabbitMq` with the container to keep them.
- Defaults: `TestTimeout` 30 s, `TestInactivityTimeout` 1.2 s.
- `await harness.Consumed.Any<T>(filter)` waits only while the harness is active. After the bus has
  been idle longer than `TestInactivityTimeout`, `Any` returns `false` at once (1 ms), even for a
  message that is consumed 500 ms later. With one harness per class or collection fixture, later
  tests see stale `false` results. Poll with your own timeout instead.
- Sync `Published.Select<T>(filter)` waits up to the inactivity timeout before it returns; inside a
  polling loop that is fine.
- `Consumed` contains messages whose consumer threw. The consumer harness
  (`GetConsumerHarness<T>().Consumed`) even keeps the first failed attempt of a message that a retry
  then completed. Check failures with `harness.Published.Select<Fault<T>>(filter)` (published only when
  retries are exhausted) or `x.Exception` on the bus-level `harness.Consumed` records.
- `Any<T>()` without a filter passes on any message of that type, including other tests' messages.
  Filter on this test's `OrderId` every time; generate a unique id per test.

## Polling helper

```csharp
private static async Task WaitUntilAsync(Func<Task<bool>> condition, int timeoutSeconds = 30)
{
    var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
    while (!await condition())
    {
        if (DateTime.UtcNow > deadline)
        {
            throw new TimeoutException("Condition was not met in time");
        }

        await Task.Delay(100);
    }
}
```

No `Task.Delay(5000)` followed by an assertion: it is slow when the system is fast and flaky when it
is slow.

## Negative assertions ("nothing was published")

Wait for a positive signal first, then assert the absence:

```csharp
await WaitUntilAsync(() => Task.FromResult(
    harness.Consumed.Select<ShipmentCreatedEvent>(x => x.Context.Message.OrderId == orderId).Count() == 2));

harness.Published.Select<StockReservationFailedEvent>(x => x.Context.Message.OrderId == orderId).ShouldBeEmpty();
harness.Published.Select<Fault<ShipmentCreatedEvent>>(x => x.Context.Message.Message.OrderId == orderId).ShouldBeEmpty();
```

A consumer publishes before its consume completes, so once both copies are consumed, a publish that
was going to happen is already recorded.

## WebApplicationFactory tests with the app's real bus

When the app's host already starts MassTransit on a RabbitMQ container (no harness):

- Publish with `factory.Services.GetRequiredService<IPublishEndpoint>()` (or `IBus`) and poll the
  database.
- To count consumptions, connect an observer:
  `bus.ConnectConsumeMessageObserver(observer)` with an `IConsumeMessageObserver<T>` that counts
  `PostConsume` for this test's id and records `ConsumeFault`. Dispose the handle at the end.
- To see what a consumer published, connect an `IPublishObserver` with `bus.ConnectPublishObserver`
  and record `context.Message` in `PostPublish`. Measured on RabbitMQ: a publish made through
  `context.Publish` inside the consumer is recorded before that consumer's `PostConsume` runs. So
  "nothing was published" is: wait for `PostConsume`, then assert the record is empty. No sleep.
- A temporary receive endpoint bound to the event (`bus.ConnectReceiveEndpoint(e => e.Handler<T>(...))`)
  proves routing through the broker, but its messages arrive after the consume completes. Use it for
  positive checks (poll until it arrives), not for "nothing arrived".

```csharp
public sealed class PublishedMessages<T> : IPublishObserver where T : class
{
    private readonly ConcurrentQueue<T> _messages = new();
    public IReadOnlyList<T> Messages => _messages.ToArray();

    public Task PrePublish<TMessage>(PublishContext<TMessage> context) where TMessage : class => Task.CompletedTask;
    public Task PostPublish<TMessage>(PublishContext<TMessage> context) where TMessage : class
    {
        if (context.Message is T message) _messages.Enqueue(message);
        return Task.CompletedTask;
    }
    public Task PublishFault<TMessage>(PublishContext<TMessage> context, Exception exception) where TMessage : class => Task.CompletedTask;
}

// using var handle = bus.ConnectPublishObserver(published);
```
- A unique-index race between two concurrent copies costs one retry interval. With a 5 s first retry,
  give the duplicate test a timeout well above that.
- Reset the database before each test, but not the broker. Unique ids per test keep leftover messages
  from matching.

## Unit tests without a broker

- The consumer is thin; test the handler. If the consumer has logic, construct it and pass a
  `ConsumeContext<T>` from the in-memory harness, or a mock (`Mock<ConsumeContext<T>>` with `Message`
  and `CancellationToken` set). Assert published messages through the harness, not a mocked
  `Publish` call, when the publish matters.
