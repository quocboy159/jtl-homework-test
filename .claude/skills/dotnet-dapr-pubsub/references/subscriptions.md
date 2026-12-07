# Subscriptions

Three ways to tell the sidecar which route gets which topic. Use one per topic and app.

## Programmatic (default for ASP.NET Core)

The app exposes `GET /dapr/subscribe` (`app.MapSubscribeHandler()`); the sidecar reads it once at startup.
Dapr.AspNetCore builds the list from endpoint metadata:

```csharp
// Minimal API, with a dead letter topic
app.MapPost("/events/shipment-cancelled", Handle)
    .WithTopic(new TopicOptions
    {
        PubsubName = ShipmentsPubSub.Name,
        Name = ShipmentsPubSub.ShipmentCancelledTopic,
        DeadLetterTopic = ShipmentsPubSub.ShipmentCancelledDeadLetterTopic
    });

// Short form, no dead letter topic
app.MapPost("/events/shipment-created", Handle).WithTopic("pubsub", "shipment-created");

// Attribute on a lambda or controller action
app.MapPost("/events/shipment-cancelled",
    [Topic("pubsub", "shipment-cancelled", "shipment-cancelled-dead-letter", false)] (ShipmentCancelledEvent e) => ...);
```

`[Topic]` constructor with a dead letter topic (Dapr.AspNetCore 1.19.1):
`Topic(string pubsubName, string name, string deadLetterTopic, bool enableRawPayload, string[] ownedMetadatas = null, string metadataSeparator = null)`.
`TopicOptions` also has `Match` and `Priority` for content-based routing.

What the app returns from `/dapr/subscribe` (measured):

```json
[{ "pubsubName": "pubsub", "topic": "shipment-cancelled",
   "route": "events/shipment-cancelled", "deadLetterTopic": "shipment-cancelled-dead-letter" }]
```

Check the sidecar's view with `curl http://localhost:<dapr-http-port>/v1.0/metadata`: the
`subscriptions` array shows `pubsubname`, `topic`, `rules[].path`, `deadLetterTopic` and `type: PROGRAMMATIC`.
An empty array means `/dapr/subscribe` wasn't reachable (fallback auth policy, wrong `--app-port`,
`MapSubscribeHandler` missing) or the app started after the sidecar gave up waiting.

Rules:
- `/dapr/subscribe` must be anonymous. A `FallbackPolicy` that requires an authenticated user returns
  401 there and the sidecar subscribes to nothing, without an error on the app side.
- The subscriber route itself takes the sidecar's `dapr-api-token` (see SKILL.md), not a user JWT.
- Routes in the list are relative (`events/...`); Dapr adds the leading slash.

## Declarative (`Subscription`, `dapr.io/v2alpha1`)

A YAML file in the resources folder; the app needs no `/dapr/subscribe` for it.

```yaml
apiVersion: dapr.io/v2alpha1
kind: Subscription
metadata:
  name: shipment-cancelled
spec:
  pubsubname: pubsub
  topic: shipment-cancelled
  routes:
    default: /events/shipment-cancelled
  deadLetterTopic: shipment-cancelled-dead-letter
scopes:
  - stock-service
```

Use it when operations, not developers, own routing, or for apps that can't serve `/dapr/subscribe`.
`scopes` is required in practice: without it every app that loads the folder subscribes, and each gets
its own queue. Shows as `type: DECLARATIVE` in `/v1.0/metadata`.

## Streaming (`Dapr.Messaging`)

The app opens a gRPC stream to the sidecar instead of serving HTTP routes: no `--app-port`, no
`/dapr/subscribe`, no CloudEvents middleware. `services.AddDaprPubSubClient()`, then
`DaprPublishSubscribeClient.SubscribeAsync(pubsubName, topic, options, handler, ct)` in a hosted service;
the handler returns `TopicResponseAction.Success`, `Retry` or `Drop`. `DaprSubscriptionOptions` carries the
dead letter topic. Fits workers without HTTP. Not compiled for this skill: check the current Dapr .NET docs
for the exact options type before you use it.

## Dead letter topic subscriber

Something must read the dead letter topic or the messages pile up in a queue nobody looks at.
Options: a small endpoint in the same app that logs with ids and raises an alert, or an operator tool.
Never re-publish dead letters automatically in a loop; a human decides (fix data, then replay).

```csharp
app.MapPost("/events/shipment-cancelled-dead-letter", (ShipmentCancelledEvent evt, ILogger<Program> logger) =>
    {
        logger.LogError("ShipmentCancelled for order {OrderId} was dead-lettered", evt.OrderId);
        return Results.Ok();
    })
    .WithTopic(ShipmentsPubSub.Name, ShipmentsPubSub.ShipmentCancelledDeadLetterTopic)
    .RequireAuthorization(DaprPubSubSetup.SidecarPolicy);
```

## Bulk subscribe

`WithBulkSubscribe(...)` / `[BulkSubscribe]` deliver many messages in one request and expect a status
per entry. Only for high-volume topics; the per-message idempotency rules stay the same.
