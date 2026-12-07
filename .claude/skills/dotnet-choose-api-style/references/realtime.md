# Real-time push: SSE, SignalR, WebSockets, polling

API names here were compiled on net10.0 (SDK 10.0.401) in Nov 2026: `TypedResults.ServerSentEvents`,
`SseItem<T>`, `AddSignalR().AddStackExchangeRedis(...)` (`Microsoft.AspNetCore.SignalR.StackExchangeRedis`
10.0.x), `CloseOnAuthenticationExpiration`. The SignalR scale-out rules are from the ASP.NET Core
"SignalR production hosting and scaling" docs, checked Nov 2026.

## Pick by direction first

| Need | Pick | Why |
|---|---|---|
| Server tells the client something changed; client only watches | **SSE** | Plain HTTP, native `EventSource`, auto reconnect with `Last-Event-ID`, easy to debug |
| Client also sends messages, or you need groups and per-user targeting | **SignalR** | Hubs, groups, `Clients.User`, .NET/JS/Java/Swift clients, transport fallbacks |
| A custom or binary protocol you must speak | **Raw WebSockets** | Full control; you build reconnect, groups, auth and scale-out |
| Updates are rare and 30-60 s staleness is fine | **Polling** (with `ETag`) | No open connections; fallback, not the plan |
| Mobile app in the background | **Push notifications** (APNs/FCM through your provider) | Open connections die when the OS suspends the app |
| GraphQL is already the API | Subscriptions | Run over WebSockets: same scale-out work as SignalR |

Polling math: 10,000 open pages polling every 2 seconds is 5,000 requests per second, most of them
answering "nothing changed".

## SSE in .NET 10

```csharp
app.MapGet("/api/shipments/{number}/events", (string number, HttpRequest request, CancellationToken ct) =>
{
    var lastEventId = request.Headers["Last-Event-ID"].ToString();
    return TypedResults.ServerSentEvents(tracking.StatusChangesSince(number, lastEventId, ct));
});

// each item: new SseItem<ShipmentStatusChanged>(change, "status") { EventId = change.Sequence.ToString() }
```

Rules:
- Give every event an id (`SseItem<T>.EventId`). On reconnect the browser sends `Last-Event-ID`; replay
  what the client missed from a store (for example the shipment's status history), then go live.
- `SseItem<T>.ReconnectionInterval` sets the browser's retry delay.
- Events are text (JSON). One-way only: the client changes things through normal REST calls.
- Authorize the stream like a GET: check the caller may see that shipment before streaming.

## SSE in production

- **Fan-out across instances.** SSE needs no sticky sessions: each connection is one long HTTP request
  to one instance. But a status change handled on instance A must reach clients connected to instance
  B. Every instance subscribes to a shared source (Redis pub/sub, or its own subscription on the
  broker). An in-process `Channel` only works on one instance. Redis pub/sub is fire-and-forget: a
  message sent while an instance reconnects is lost. Send the current state on every (re)connect, and
  publish status changes through the outbox if a missed update matters.
- **Proxies.** Turn off response buffering for the stream (for nginx, `proxy_buffering off`) and check
  idle timeouts on the load balancer; send a heartbeat event if the proxy closes quiet connections.
- **Browser connection limit.** Over HTTP/1.1 a browser opens at most 6 connections per origin,
  shared by all tabs. Serve over HTTP/2, and use one stream per page that carries every shipment the
  page watches.
- **Auth.** `EventSource` can't set an `Authorization` header. Use cookie auth on the same site, a
  fetch-based SSE client that sends headers, or a short-lived token in the query string (then keep
  `Microsoft.AspNetCore.Hosting` logs at `Warning` so URLs with tokens aren't logged, and use HTTPS).
- **Capacity.** Every open stream holds a connection and memory. Estimate peak concurrent viewers,
  not requests per second.

## SignalR

```csharp
builder.Services.AddSignalR()
    .AddStackExchangeRedis(redisConnectionString, options =>
        options.Configuration.ChannelPrefix = RedisChannel.Literal("shipments"));

app.MapHub<TrackingHub>("/hubs/tracking", options => options.CloseOnAuthenticationExpiration = true);
```

Scale-out rules (docs, checked Nov 2026):
- More than one instance needs a backplane: Redis, or Azure SignalR Service.
- Sticky sessions are required, **including with the Redis backplane**, except when: the app runs on a
  single server, or it uses Azure SignalR Service, or all clients use WebSockets only **and** set
  `SkipNegotiation`.
- Persistent connections use server connections and memory even when idle. Scale by concurrent clients,
  not by messages.

Auth rules:
- Browsers send the JWT as `?access_token=` on WebSockets and SSE transports. Read it in
  `JwtBearerEvents.OnMessageReceived` only for hub paths (`/hubs`), keep URL logging at `Warning`, use
  HTTPS.
- The token is checked when the connection opens, not after. `CloseOnAuthenticationExpiration = true`
  closes it when the token expires; the client's `accessTokenFactory` returns a fresh token on reconnect.
- Default maximum incoming message size is 32 KB (`MaximumReceiveMessageSize`).
- CORS doesn't protect WebSocket connections; allow only known origins and validate them.

## Raw WebSockets

`app.UseWebSockets()` and `HttpContext.WebSockets.AcceptWebSocketAsync()`. You own message framing,
reconnect, heartbeats, groups, auth and scale-out. Pick it only for a protocol SignalR can't carry, or
an existing client that already speaks a custom WebSocket protocol.

## Mobile apps

- SSE and SignalR work while the app is in the foreground. When the OS suspends the app, the connection
  is gone. Status changes that matter while the app is closed go through push notifications.
- On resume: GET the current state over REST, then reconnect the stream.
- Mobile networks drop connections often; design for reconnect plus re-sync, not for a stable socket.
- Native apps have no built-in `EventSource`; use an SSE client library or the SignalR client for the
  platform.
