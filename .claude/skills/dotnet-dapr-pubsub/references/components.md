# Pub/sub components

A component is a YAML file the sidecar loads from `--resources-path` (or `~/.dapr/components` after a
full `dapr init`; `dapr init --slim` leaves that folder empty). `metadata.name` is the pubsub name the
code passes to `PublishEventAsync` and `WithTopic`. Swapping the broker means swapping this file, not code.

## RabbitMQ (`pubsub.rabbitmq`)

See `examples/dapr/components/pubsub.yaml` for the full file.

| Field | Default (docs v1.19) | Set to | Why |
|---|---|---|---|
| `connectionString` | none | `envRef` or `secretKeyRef` | Never a literal `amqp://user:password@host` in a shipped file |
| `durable` | `false` | `"true"` | Queue survives a broker restart |
| `deletedWhenUnused` | `true` (the docs example sets `false`) | `"false"` | With `true` the queue and the exchange are deleted when the last subscriber stops |
| `deliveryMode` | `0` | `"2"` | Persistent messages; `0` messages are lost on a broker restart |
| `autoAck` | `false` | `"false"` | `true` acks before your handler runs |
| `requeueInFailure` | `false` | `"false"` + a resiliency policy | `true` without a limit is a hot redelivery loop |
| `prefetchCount` | `0` (all) | `"10"` or similar | Bounded memory and fair spreading across replicas |
| `publisherConfirm` | `false` | `"true"` | Publish returns after the broker accepted the message |
| `enableDeadLetter` | `false` | leave off | Broker-level DLX; use the Dapr dead letter topic instead (visible to Dapr subscribers) |
| `consumerID` | the app id | leave unset | Replicas of one app share one queue and compete |
| `exchangeKind` | `fanout` | leave | One exchange per topic |

Measured with Dapr 1.19.1 and RabbitMQ 3 (`rabbitmqctl list_queues`):

- Exchange name = topic (`shipment-cancelled`, fanout, durable). Queue name = `{consumerID}-{topic}`
  (`stock-service-shipment-cancelled`). Changing the app id creates a new queue and strands the old one
  with whatever is still in it: drain or move it before you rename.
- Component with only `connectionString`: the queue was created auto-delete. After the subscriber
  stopped, the queue and exchange were gone, and an event published while it was down was lost.
  The same test with `durable: true` + `deletedWhenUnused: false` delivered the event after the restart.
- Without `auth.secretStore`, a `secretKeyRef` is ignored with only a warning ("references a secret
  store that isn't loaded"), and the component silently falls back to `localhost:5672` with
  `guest/guest`. On a dev machine with a local RabbitMQ that looks like it works.

## Connection secrets

Local and Aspire (the sidecar's environment):

```yaml
- name: connectionString
  envRef: PUBSUB_RABBITMQ_CONNECTION     # names starting with DAPR_ are rejected
```

Production (secret store component, e.g. Kubernetes secrets, Azure Key Vault, HashiCorp Vault):

```yaml
spec:
  metadata:
    - name: connectionString
      secretKeyRef:
        name: rabbitmq
        key: connectionString
auth:
  secretStore: kubernetes        # required; without it the ref is ignored (see above)
```

`amqp://guest:guest@localhost:5672` is the RabbitMQ default user and works only from localhost.
Use it in local examples only, with a "local only" comment.

## Scopes

`scopes:` on a component lists the app ids that may load it. Add it when more apps share the
resources folder than use pub/sub. Topic-level access (`publishingScopes`, `subscriptionScopes`,
`allowedTopics`) exists as component metadata if a topic must be limited to one publisher.

## Redis Streams (`pubsub.redis`)

```yaml
apiVersion: dapr.io/v1alpha1
kind: Component
metadata:
  name: pubsub
spec:
  type: pubsub.redis
  version: v1
  metadata:
    - name: redisHost
      value: localhost:6379        # local only
    - name: redisPassword
      envRef: PUBSUB_REDIS_PASSWORD
    - name: maxLenApprox
      value: "100000"              # cap the stream or it grows forever
    - name: processingTimeout
      value: "60s"                 # unacked messages are reclaimed after this
```

Redis needs persistence (AOF) on the server for messages to survive a Redis restart. Consumer group =
app id, same "one group per app" rule as RabbitMQ queues. Keep the pubsub name (`pubsub`) the same when
you swap brokers; the code doesn't change.

## Load order and hot reload

- `dapr run --resources-path <dir>` can be passed several times. Every `.yaml` in the folder is loaded:
  components, `Resiliency`, `Subscription` (v2alpha1) and `Configuration` objects.
- daprd 1.19 hot-reloads components, subscriptions and resiliency from the folder (log line
  "Hot reloading enabled"). Restart anyway after changing queue settings: an existing queue keeps the
  arguments it was declared with.
