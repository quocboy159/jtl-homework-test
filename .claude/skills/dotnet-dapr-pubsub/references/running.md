# Running locally: dapr run and Aspire

Checked with Dapr CLI and runtime 1.19.1 installed by `dapr init --slim` (daprd, placement and
scheduler binaries in `~/.dapr/bin`, no containers, empty `~/.dapr/components`), .NET 10 and Aspire 13.6.5.

## dapr run (one terminal per service)

```bash
# Local only: guest:guest is RabbitMQ's localhost-only default user.
export PUBSUB_RABBITMQ_CONNECTION=amqp://guest:guest@localhost:5672
export APP_API_TOKEN=local-dev-token-change-me    # same value for app and sidecar (both inherit it)
export ASPNETCORE_ENVIRONMENT=Development

dapr run --app-id stock-service --app-port 5152 --dapr-http-port 3501 --dapr-grpc-port 50002 \
  --resources-path ./dapr/components --scheduler-host-address "" \
  -- dotnet run --project src/Stocks/StockService.Host --no-launch-profile --urls http://localhost:5152

dapr run --app-id shipment-service --app-port 5005 --dapr-http-port 3502 --dapr-grpc-port 50003 \
  --resources-path ./dapr/components --scheduler-host-address "" \
  -- dotnet run --project src/Shipments/ShipmentService.Host --no-launch-profile --urls http://localhost:5005
```

Rules:
- `--resources-path` is required with `--slim`. Without it the sidecar has no `pubsub` and every
  publish fails with `404 ERR_PUBSUB_NOT_FOUND` (`DaprException` in .NET).
- `--app-port` is the plain HTTP port. The HTTPS port, or `UseHttpsRedirection` answering 307, makes
  every delivery a non-2xx, so it is retried and dead-lettered.
- Give each sidecar its own `--dapr-http-port`/`--dapr-grpc-port`. `dapr run` sets `DAPR_HTTP_PORT`
  and `DAPR_GRPC_PORT` for the app it starts, so `AddDaprClient()` finds the right sidecar.
- `--scheduler-host-address ""` turns off the scheduler client: slim mode doesn't run the scheduler,
  and without the flag the log fills with "Failed to connect to scheduler host". Placement connection
  errors may still appear; pub/sub doesn't use placement.
- `dapr run` passes the shell's environment to both the app and daprd: `APP_API_TOKEN` must be set
  for both or every delivery gets 401 (retried, then dead-lettered).

## Check it works

```bash
curl -s http://localhost:3501/v1.0/metadata          # components: pubsub; subscriptions: your topic + DLT
dapr publish --publish-app-id stock-service --pubsub pubsub --topic shipment-cancelled \
  --data '{"shipmentId":"6f1c...","shipmentNumber":"10000001","orderId":"ORD-1","products":[{"product":"Book","quantity":3}],"cancelledAt":"2026-11-12T10:00:00Z"}'
# or through the HTTP API of any sidecar:
curl -X POST http://localhost:3501/v1.0/publish/pubsub/shipment-cancelled -H 'Content-Type: application/json' -d '{...}'
```

Publish the same payload twice and check the quantity changed once. Stop the subscriber, publish,
start it again: the event must still arrive (durable queue). `dapr list` shows running sidecars;
`dapr stop --app-id <id>` stops one.

Cleanup after experiments: queues are `{app-id}-{topic}`, exchanges are named after the topic. Delete
the ones you created (RabbitMQ UI, `rabbitmqctl delete_queue`, `rabbitmqadmin delete exchange name=...`).

## Aspire (13.x)

Verified approach (examples/AppHost.cs): run `dapr run` as an Aspire executable next to each project.
The component stays the same YAML file as above and reads the connection from `envRef`, which Aspire
fills from its own RabbitMQ resource:

```csharp
builder.AddExecutable("stock-service-dapr", "dapr", builder.AppHostDirectory,
        "run", "--app-id", "stock-service", "--dapr-http-port", "3501", "--dapr-grpc-port", "50002",
        "--resources-path", componentsPath, "--scheduler-host-address", "")
    .WithArgs(c => { c.Args.Add("--app-port"); c.Args.Add(stockService.GetEndpoint("http").Property(EndpointProperty.Port)); })
    .WithEnvironment("PUBSUB_RABBITMQ_CONNECTION", rabbitMq.Resource.ConnectionStringExpression)
    .WithEnvironment("APP_API_TOKEN", appApiToken)
    .WaitFor(rabbitMq).WaitFor(stockService);
```

Measured with Aspire 13.6.5: daprd connected to the Aspire RabbitMQ container's port, the resiliency file
was loaded, 1 + 2 retries then the dead letter topic. Use `EndpointProperty.Port` (the proxied port);
`TargetPort` fails with "portForServing ... is not produced by this Executable".

### CommunityToolkit.Aspire.Hosting.Dapr

Latest stable is 13.0.0 (Nov 2025, needs Aspire.Hosting >= 13.0.0; newer builds are betas, checked
Nov 2026). `Aspire.Hosting.Dapr` 9.x is deprecated in its favor.

```csharp
builder.AddProject<Projects.StockService_Host>("stock-service")
    .WithDaprSidecar(new DaprSidecarOptions { AppId = "stock-service", ResourcesPaths = [componentsPath] });
```

What happened with 13.0.0 on Aspire 13.6.5:

| Setup | Result |
|---|---|
| `ResourcesPaths` only, component with a fixed connection | Works: sidecar starts, resiliency loaded, DLT works |
| `AddDaprComponent("pubsub", "pubsub.rabbitmq").WithMetadata("connectionString", rabbitMq.Resource.ConnectionStringExpression)` + `.WithReference(pubSub)` | Sidecar stays **Waiting** ("Waiting for dependencies: pubsub") forever |
| Same with a secret parameter in the metadata | Starts, but the generated YAML has a `secretKeyRef` without `auth.secretStore`; daprd ignores it and connects to `localhost:5672` as guest |
| `.WithEnvironment(...)` on the sidecar | Doesn't compile: the sidecar resource has no environment |

So with the toolkit, only use it when the components need nothing from Aspire (for example a broker you
run outside Aspire), or move to the executable approach above. Re-test when a stable 13.x newer than
13.0.0 ships.

Aspire's RabbitMQ gets a new port and a generated password per run; never copy them into YAML.
