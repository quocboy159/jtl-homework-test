# Testing Dapr pub/sub without a sidecar

`WebApplicationFactory` starts the app without daprd. Two consequences:
- Every real `PublishEventAsync` throws `DaprException` (gRPC Unavailable). Replace `DaprClient`.
- Nothing delivers events. Call the subscriber route yourself, the way the sidecar does.

`examples/SubscriberTests.cs` has all of the below; 9 tests pass against PostgreSQL 17 in Testcontainers.

## Replace DaprClient

`DaprClient` is abstract with dozens of members, so substitute it instead of subclassing:

```csharp
public DaprClient DaprClient { get; } = Substitute.For<DaprClient>();

protected override void ConfigureWebHost(IWebHostBuilder builder) =>
    builder.ConfigureTestServices(services =>
    {
        services.RemoveAll<DaprClient>();
        services.AddSingleton(DaprClient);
    });

// assert
await factory.DaprClient.Received(1).PublishEventAsync(
    ShipmentsPubSub.Name, ShipmentsPubSub.ShipmentCancelledTopic,
    Arg.Is<ShipmentCancelledEvent>(x => x.OrderId == "ORD-1"), Arg.Any<CancellationToken>());

// publish failure
factory.DaprClient
    .PublishEventAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ShipmentCancelledEvent>(), Arg.Any<CancellationToken>())
    .Returns(Task.FromException(new DaprException("sidecar unavailable")), Task.CompletedTask);
```

Reset the substitute before each test (`ClearReceivedCalls()`, `ClearSubstitute()`) when the factory is
shared. If the repo has no mocking library, a thin `IShipmentEventsPublisher` around `DaprClient` with a
hand-written fake is fine; don't add a mocking library only for this.

## Deliver like the sidecar

```csharp
var cloudEvent = new
{
    specversion = "1.0", id = Guid.NewGuid().ToString(), source = "shipment-service",
    type = "com.dapr.event.sent", topic = "shipment-cancelled", pubsubname = "pubsub",
    datacontenttype = "application/json", data = shipmentCancelled
};
using var request = new HttpRequestMessage(HttpMethod.Post, "/events/shipment-cancelled")
{
    Content = new StringContent(JsonSerializer.Serialize(cloudEvent, JsonSerializerOptions.Web),
        Encoding.UTF8, "application/cloudevents+json")
};
request.Headers.Add("dapr-api-token", AppApiToken);
```

This goes through `UseCloudEvents()`, the token check and model binding, so a missing middleware or a
renamed property fails the test. Posting the bare event JSON skips all of that.

## The tests a subscriber needs

| Test | Assert |
|---|---|
| `GET /dapr/subscribe` | contains `pubsubName`, `topic`, `route` and `deadLetterTopic` for your topic |
| First delivery | 200, empty body, state changed once |
| Same event delivered twice | 200 both times, state changed once |
| 5 deliveries in parallel (`Task.WhenAll`) | state changed once (proves the conditional update, not just a pre-check) |
| Nothing to undo (never decreased, unknown order) | 200, state unchanged, marker written if the design uses one |
| Invalid event | 200 with `"DROP"` (or the status your contract table says) |
| No `dapr-api-token` | 401 |
| Publisher: success | one publish with the right topic and payload, after the save |
| Publisher: `DaprException` | state saved, caller gets the documented error, a repeat publishes again |

Set `APP_API_TOKEN` before the host is built (environment variable in the fixture, like the other
settings), or every test gets 401.

## End to end with a real sidecar

- Local: `dapr run` for the subscriber (references/running.md), then `dapr publish` twice and query the
  database. Good as a manual or scripted smoke test; too slow and port-bound for every test run.
- `Dapr.Testcontainers` 1.19.1 (Apache-2.0) starts daprd, placement and scheduler in containers
  (`DaprHarnessBuilder(componentsDir).BuildPubSub()`, `.ForHarness(harness).ConfigureServices(...)
  .ConfigureApp(...).BuildAndStartAsync()`). It hosts its own test app rather than your
  `WebApplicationFactory`, and pulls the daprd images. API read from the package, not run here.
