# gRPC: what it costs and when it pays

Facts marked "(sample)" were checked in the compiled sample in `examples/grpc/` (net10.0, SDK
10.0.401, Grpc.AspNetCore 2.85.0, checked Nov 2026). Facts marked "(compiled)" were compiled in a
scratch net10.0 project with the same packages. Facts marked "(docs)" come from the ASP.NET Core and
gRPC docs; re-check them for your version.

Use this file to judge the cost of gRPC in the decision. Don't copy the sample into the user's project.

## When gRPC pays

- Internal service-to-service calls where you own both sides.
- High call rates with small messages, tight latency budgets, or a strict typed contract.
- Streaming: server streaming (live updates to a service), client streaming (a sender pushing many
  messages), bidirectional.
- Polyglot internal services that can all generate code from one `.proto`.

When it doesn't:

- Browser clients. Browsers can't speak native gRPC (they don't expose HTTP/2 trailers). You need
  gRPC-Web or JSON transcoding, and REST is simpler than both.
- Third-party developers. They expect REST, OpenAPI and `curl`.
- Infrastructure without HTTP/2 end to end.
- Low call rates and a team without proto tooling. HTTP with JSON is fast enough for hundreds of calls
  per second; measure before you switch.

## Packages (checked Nov 2026)

| Side | Package | Note |
|---|---|---|
| Server | `Grpc.AspNetCore` 2.85.0 | brings `Grpc.Tools` and `Google.Protobuf` |
| Client | `Grpc.Net.ClientFactory` 2.85.0, `Google.Protobuf` 3.36.2, `Grpc.Tools` 2.85.0 | `AddGrpcClient<T>`, codegen |
| Browser bridge | `Grpc.AspNetCore.Web` 2.85.0 | gRPC-Web |
| Browser bridge | `Microsoft.AspNetCore.Grpc.JsonTranscoding` 10.0.x | HTTP/JSON from the same service |

## Contract

```proto
package shipments.v1;

service ShipmentTracking {
  rpc GetShipment (GetShipmentRequest) returns (ShipmentReply);
  rpc WatchShipmentStatus (WatchShipmentStatusRequest) returns (stream ShipmentStatusUpdate);
}
```

Rules:
- Field numbers are the wire contract. Never renumber or reuse one; mark removed fields `reserved`.
- Adding fields is safe: old clients ignore unknown fields. Changing a field's type is a breaking change.
- Enums start with `<NAME>_UNSPECIFIED = 0`. The C# generator strips the prefix
  (`ShipmentStatus.Dispatched`) (sample).
- Version the package (`shipments.v1`). A breaking change is a new package, served side by side.
- One `.proto`, two codegen modes: `GrpcServices="Server"` in the service, `GrpcServices="Client"` in
  the caller. The sample links one file into both projects (sample). Share it through a contracts
  package or a shared folder, not by copy-paste.

## Server

```csharp
builder.Services.AddGrpc(options => options.EnableDetailedErrors = builder.Environment.IsDevelopment());
app.MapGrpcService<ShipmentTrackingService>();
```

Rules:
- Errors are gRPC status codes, not HTTP codes: `throw new RpcException(new Status(StatusCode.NotFound, ...))`
  (sample). Map your `Result` errors to `NotFound`, `InvalidArgument`, `FailedPrecondition`,
  `PermissionDenied` at the edge, the same way REST maps them to Problem Details.
- A server stream writes with `responseStream.WriteAsync(message, context.CancellationToken)` and ends
  when the client cancels or the deadline passes (sample).
- `Timestamp.FromDateTime` throws unless the `DateTime` kind is `Utc`.
- One host can serve REST and gRPC side by side. The sample maps a REST endpoint next to the gRPC
  service (sample).

## Client

```csharp
builder.Services.AddGrpcClient<ShipmentTracking.ShipmentTrackingClient>(options =>
    options.Address = new Uri(builder.Configuration["Services:Shipments:GrpcUrl"]!));

var reply = await client.GetShipmentAsync(request, deadline: DateTime.UtcNow.AddSeconds(2), cancellationToken: ct);
```

Rules:
- Always pass a deadline. Without one a call can wait forever.
- Failures arrive as `RpcException` with a `StatusCode`. Cancelling a call raises
  `RpcException` with `StatusCode.Cancelled`, not `OperationCanceledException`. In the sample, a
  `BackgroundService` without that catch crashed the host on shutdown (sample).
- Server streams don't resume. When the connection drops, the client subscribes again and re-reads the
  current state. There is no Last-Event-ID like in SSE (sample: the watcher loops and re-subscribes).
- Retries go in the channel's service config and only for safe status codes (compiled):

```csharp
.ConfigureChannel(options =>
{
    options.ServiceConfig = new ServiceConfig
    {
        MethodConfigs = { new MethodConfig { Names = { MethodName.Default }, RetryPolicy = new RetryPolicy
        {
            MaxAttempts = 3, InitialBackoff = TimeSpan.FromMilliseconds(200), MaxBackoff = TimeSpan.FromSeconds(2),
            BackoffMultiplier = 2, RetryableStatusCodes = { StatusCode.Unavailable }
        } } }
    };
});
```

## The HTTP/2 path

- Without TLS, Kestrel speaks HTTP/2 only on an endpoint set to `Http2`. `Http1AndHttp2` picks HTTP/2
  through TLS (ALPN), so plain-HTTP gRPC fails on it. The sample runs REST on an `Http1` endpoint and
  gRPC on an `Http2` endpoint (sample, `Shipments.Grpc/appsettings.json`).
- Every proxy, ingress and load balancer between caller and service must forward HTTP/2 and trailers.
  Ask before you pick gRPC (docs).
- Load balancing: one HTTP/2 connection carries every call. A TCP (L4) load balancer sends all calls on
  that connection to one instance, so the other instances sit idle (docs). Use an L7 balancer that
  balances per call, or client-side balancing (compiled):

```csharp
builder.Services
    .AddGrpcClient<ShipmentTracking.ShipmentTrackingClient>(o => o.Address = new Uri("dns:///shipments-grpc:5101"))
    .ConfigureChannel(o =>
    {
        o.Credentials = ChannelCredentials.Insecure;
        o.ServiceConfig = new ServiceConfig { LoadBalancingConfigs = { new RoundRobinConfig() } };
    });
```

## Browsers: gRPC-Web and JSON transcoding

- gRPC-Web (`Grpc.AspNetCore.Web`): `app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true })` or
  `.EnableGrpcWeb()` on one service (compiled). The browser needs a generated gRPC-Web client. No client
  streaming or bidirectional calls (docs).
- JSON transcoding (`Microsoft.AspNetCore.Grpc.JsonTranscoding`): `AddGrpc().AddJsonTranscoding()` and
  `option (google.api.http) = { get: "/v1/shipments/{number}" };` on the rpc (compiled). The build fails
  with `google/api/annotations.proto: File not found` until the csproj sets
  `<IncludeHttpRuleProtos>true</IncludeHttpRuleProtos>`; the package ships `annotations.proto` and
  `http.proto` (compiled on 10.0.15).
- Use these when one gRPC service must also serve a few HTTP/JSON callers. When browsers are the main
  client, plain REST endpoints are simpler.

## Feeds between services: streaming, batching or a broker

For a sender that pushes many events (for example 2,000 scan events per second):

| Option | What you get | What you pay |
|---|---|---|
| Batched REST `POST` (100 events per request) | 20 requests per second; any HTTP stack | Receiver must be up; sender retries batches |
| gRPC client streaming | Lowest per-message overhead, typed contract | Receiver must be up; no storage; reconnect logic; HTTP/2 path |
| Message broker | Durable, buffers peaks, many consumers, replay | Broker to run; eventual consistency; outbox and idempotent consumers |

The wire format is rarely the bottleneck. One `SaveChangesAsync` per event at 2,000 events per second
is. Bulk-insert each batch into a table, acknowledge once stored, and process statuses in a background
step; give every event an id with a unique index so retries don't create duplicates.

The first question is not the wire format. It is "does the sender need an answer, and what happens to
events while the receiver is down?" That is the sync vs async decision: hand it to
`dotnet-choose-communication-style`, and state your provisional ruling in the ADR.

## Sample files

- `examples/grpc/Protos/shipments.proto`: unary `GetShipment`, server-streaming `WatchShipmentStatus`.
- `examples/grpc/Shipments.Grpc/`: csproj, `Program.cs` (gRPC + one REST endpoint), `appsettings.json`
  (Http1 and Http2 endpoints), `Tracking/ShipmentTrackingService.cs`, `Tracking/ShipmentStore.cs`
  (in-memory stand-in for the database and change feed).
- `examples/grpc/Shipments.Client/`: csproj, `Program.cs` (`AddGrpcClient`, deadline, `NotFound` to
  404), `ShipmentStatusWatcher.cs` (consumes the stream, re-subscribes, handles shutdown).
