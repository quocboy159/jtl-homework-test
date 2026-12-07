# Failures, retries and dead letters

All rows below were measured with Dapr 1.19.1, `pubsub.rabbitmq`, `requeueInFailure: false`, one
publish per row, counting how often the app endpoint was called.

## What the subscriber's answer does

| App answer | No resiliency, no dead letter topic | Resiliency `maxRetries: 2`, no DLT | `maxRetries: 2` + dead letter topic |
|---|---|---|---|
| 200, empty body | acked, 1 call | 1 call | 1 call |
| 200 `{"status":"RETRY"}` | | redelivered (3 calls when the 3rd answered SUCCESS) | same |
| 200 `{"status":"DROP"}` | dropped, 1 call | dropped, 1 call | **1 call, then sent to the DLT** (no retries) |
| 404 | dropped, 1 call | dropped | **1 call, then sent to the DLT** |
| 400 or 500 | **1 call, then gone** (queue empty) | 3 calls, then gone | 3 calls, then sent to the DLT |

Read it as:
- **Success** (including "already done", "nothing to do"): 200 with an empty body.
- **Transient** (database down, lock timeout, a race you can retry): throw or return 500, or
  `{"status":"RETRY"}`. The resiliency policy bounds the attempts; then the dead letter topic.
- **Poison** (invalid payload, contract mismatch, business rule that will never pass): `{"status":"DROP"}`.
  With a dead letter topic it goes there at once; without one it is gone with only a warning in the
  sidecar log. 404 behaves the same, which is why a "not found" for a duplicate or an unknown id is wrong.
- A business "no" is not a failure. "Shipment already cancelled", "stock never decreased" and
  "duplicate" are 200. Returning 400 for them just burns retries and dead-letters a valid event.

## Resiliency spec

```yaml
apiVersion: dapr.io/v1alpha1
kind: Resiliency
metadata:
  name: pubsub-resiliency
scopes: [stock-service]
spec:
  policies:
    retries:
      pubsubInbound:
        policy: exponential     # or constant + duration: 5s
        maxInterval: 30s
        maxRetries: 5           # -1 (the default) = forever
  targets:
    components:
      pubsub:                   # the component name
        inbound:                # delivery to this app's subscribers
          retry: pubsubInbound
```

- `maxRetries: 5` gave 6 calls, then the dead letter topic (measured with this exact file).
- `inbound` = sidecar to app (your subscriber). `outbound` = app to broker (publish). Set outbound
  retries only if publish errors are common; the caller already gets a `DaprException` it can handle.
- `matching.httpStatusCodes` on a retry policy limits which codes are retried; leave it unset for
  pub/sub and use the RETRY/DROP body instead, it is easier to read in code.
- Retries happen in the sidecar while it holds the message. During a long backoff the message is
  unacked, so `prefetchCount` messages can sit waiting behind it. Keep `maxInterval` modest.
- The Resiliency file is loaded from the same `--resources-path`; the log says
  `Loading Resiliency configuration: <name>`. No such line means no retries.

## Don't retry in three places

| Layer | Where | Use it? |
|---|---|---|
| Dapr resiliency `inbound` | `resiliency.yaml` | Yes, the one place for subscriber retries |
| Broker requeue | `requeueInFailure: true` | No. Unbounded: 20 redeliveries in under 5 s in a test, forever until success |
| In-code retry (Polly around the handler, `for` loops) | handler | No, except a short retry on a database deadlock inside one attempt |
| EF Core `EnableRetryOnFailure` | DbContext | Fine; it retries one command, not the message |

Stacked layers multiply: 4 Polly attempts x 6 Dapr attempts = 24 handler runs for one poison message.

## Lost-event windows (no outbox)

- **Publisher**: `SaveChanges` succeeded, `PublishEventAsync` failed (sidecar down, broker down,
  component missing). Publish after save, catch `DaprException`, tell the caller, and make the request
  safe to repeat (republish when the state change is already done). Closing the window for good needs
  an outbox, which this skill does not cover.
- **Subscriber**: defaults that auto-delete the queue, `deliveryMode: 0`, or a 500 with no resiliency
  policy and `requeueInFailure: false` (consumed once, gone). All fixed in config, see components.md.

## Ordering

Dapr gives no ordering guarantee across topics, and RabbitMQ only per queue with one consumer.
A `ShipmentCancelled` (Dapr) can overtake the `ShipmentCreated` (another bus) for the same order.
Design the subscriber for it: when there is nothing to undo yet, record "cancelled" under the same
idempotency key so the late "created" handler skips it (see `examples/RestoreStock.cs`).
