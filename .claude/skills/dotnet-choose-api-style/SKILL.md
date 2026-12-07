---
name: dotnet-choose-api-style
description: >
  Choose the API style per client and use case in ASP.NET Core: REST with Minimal APIs and OpenAPI,
  gRPC (with gRPC-Web or JSON transcoding for browsers), GraphQL with Hot Chocolate, Server-Sent Events
  (TypedResults.ServerSentEvents), SignalR, or raw WebSockets. Interviews first (clients, interaction
  shape, field needs, push direction, HTTP/2 path, instance count), scores the options in a decision
  table, recommends per client instead of one style for everything, names flip conditions, and writes
  an ADR to docs/adr/NNNN-<slug>.md.
  USE FOR: "REST or GraphQL", "should we use gRPC", "SignalR or SSE", "WebSockets or server-sent
  events", "real-time updates to the browser", "live updates for web and mobile", "one API for web and
  mobile", "is GraphQL worth it", "which API style for each client".
  DO NOT USE FOR: sync vs async messaging between services (use dotnet-choose-communication-style),
  system architecture (dotnet-choose-architecture), or writing endpoints, hubs, proto files and
  resolvers (dotnet-add-feature).
---

# Choose the API Style per Client

Agents pick one API style by habit: GraphQL because it is "flexible", SignalR for anything live, gRPC
because it is "fast". Each has a cost the agent doesn't mention: schema governance, a backplane and
sticky sessions, an HTTP/2 path browsers can't use. This skill decides per client and per interaction,
with numbers, and records the result in an ADR. It writes no code.

The gRPC files in `examples/grpc/` are copied unchanged from a net10.0 sample that builds with warnings
as errors on .NET SDK 10.0.401 (Grpc.AspNetCore 2.85.0, checked Nov 2026) and was run end to end.
GraphQL notes come from a Hot Chocolate 15.1.5 sample (May 2025), re-compiled on 16.7.5 in Nov 2026.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`, the solution layout and `docs/adr/` (or the repo's ADR folder) for
   numbering and earlier API decisions.
2. Find what already exists and say what switching would cost:

| Look for | Means |
|---|---|
| `MapGet`/`MapPost`, controllers, `AddOpenApi`, `AddProblemDetails` | REST already in place |
| `AddGraphQLServer`, `schema.graphql` | GraphQL (Hot Chocolate) |
| `.proto`, `AddGrpc`, `MapGrpcService`, `AddGrpcClient` | gRPC |
| `TypedResults.ServerSentEvents`, `text/event-stream` | SSE |
| `AddSignalR`, `MapHub`, `UseWebSockets` | SignalR / WebSockets |

3. Split the request into rows: one row per client and interaction (a page read, a live update, a
   partner integration, a service feed). The answer is a table, not one word.
4. A feed between services where the sender doesn't need an answer is a sync vs async question first.
   Give a provisional ruling here and hand it to `dotnet-choose-communication-style`.

## Interview: one message, no recommendation

```text
Before I recommend, I need a few answers (one line each is fine):
1. Clients: which apps call this API (browser SPA, server-rendered web, mobile, internal .NET
   services, third-party developers)? How many distinct client apps?
   Why: third parties push toward REST; 2+ different frontends can justify GraphQL.
2. Interactions per client: request/response, screens combining many resources, one-way server push,
   two-way real time, or a high-volume stream?
   Why: push direction decides SSE vs SignalR; volume decides streaming, batching or a broker.
3. Do clients need different fields of the same data? How many calls does a typical screen make?
   Why: 3+ calls per screen or diverging fields is the GraphQL trigger.
4. Numbers: requests or events per second at peak, latency budget, payload size, concurrent viewers
   on live pages, mobile bandwidth?
   Why: only tight internal budgets justify gRPC; viewers decide connection capacity.
5. Would responses benefit from HTTP or CDN caching?
   Why: REST GETs cache; GraphQL POSTs and streams don't.
6. Do you ship every client, or are there partners or app-store versions you can't force to upgrade?
   Why: old clients make contract stability and versioning the top criterion.
7. Infrastructure: HTTP/2 end to end (proxies, ingress, load balancer)? How many server instances?
   Is Redis or a broker already there?
   Why: gRPC needs HTTP/2; push on 2+ instances needs fan-out (SignalR also a backplane).
8. Team experience with GraphQL, gRPC and SignalR? How do clients authenticate on long-lived connections?
   Why: a style nobody can run is a cost; browsers can't send headers on EventSource or WebSockets.
```

Rules:
- Ask all questions in one message. Skip the ones the user already answered.
- Non-interactive run or "just pick": the reply opens with the numbered questions, each followed by
  "Assumption: ...". The recommendation comes after them, never before. ADR Status is `Proposed` and
  Context gets "Assumptions to confirm". `Accepted` only after the user confirms.

## Score the options

| Option | Best clients | Direction | Strength | Cost | Use when |
|---|---|---|---|---|---|
| REST (Minimal APIs, Level 2) | Everyone, public APIs | Request/response | Predictable, HTTP caching, OpenAPI, Problem Details | Over/under-fetching; many calls per screen | Default |
| GraphQL (Hot Chocolate) | Several frontends with different needs | Request/response, subscriptions | Client picks fields, one round trip, filtering/sorting/paging | Schema governance, cost limits, N+1, no GET caching by default | 2+ clients diverge or chatty screens |
| gRPC | Internal services | Unary + 3 streaming modes | Binary Protobuf, typed contract, streaming | No browsers without gRPC-Web; HTTP/2 path; L7 balancing | Internal hot paths, streaming |
| SSE | Browser, any HTTP client | Server to client | Plain HTTP, `EventSource`, reconnect with `Last-Event-ID` | Text only, one-way, fan-out across instances | Notifications, progress, live status |
| SignalR | Browser, .NET, mobile | Two-way | Hubs, groups, users, fallbacks | Backplane and sticky sessions to scale out | Chat, collaboration, client input |
| Raw WebSockets | Custom clients | Two-way | Full control | You build reconnect, groups, scale-out | Custom protocol only |

Rules:
- Score each row of the request, weighted by the answers. Short cell text, no fake scores.
- Say which criteria don't discriminate (raw throughput rarely does for client-facing calls).
- Then fill the per-client table that goes into the ADR:

```text
| Client / interaction           | Style | Why (with a number)                 | Flips if                               |
| Carrier partners: status posts | REST  | 3rd parties, can't force upgrades   | a partner needs push -> webhooks       |
| Back office: shipment lists    | REST  | 1 app, 15 users, 6 filter fields    | filters pass ~10 fields -> GraphQL     |
```

## Default and when it flips

- **Default:** REST with Minimal APIs at Richardson Level 2, OpenAPI, RFC 9457 Problem Details. Add
  optional fields or new endpoints before versioning; `/v2` only for breaking changes. Mix styles per
  client.
- **GraphQL** when 2+ client apps need different fields of a connected model, screens make 3+ calls,
  or admin screens need rich filtering, sorting and paging. Keep resolvers thin over handlers, keep
  introspection off in production, commit `schema.graphql`.
- **gRPC** for internal service-to-service calls with high throughput, tight latency, strict contracts
  or streaming, when HTTP/2 works end to end. Browsers stay on REST unless gRPC-Web or JSON transcoding
  is accepted. Hundreds of calls per second within budget over HTTP JSON is not a reason to switch.
- **SSE** for one-way push. **SignalR** when clients also send, or need groups and user targeting.
  **Raw WebSockets** only for a custom protocol. Polling every few seconds is the fallback, not the plan.
- **Mobile apps in the background** get push notifications; open connections only live in the foreground.
- **High-volume feeds between services** (thousands of events per second): compare batched REST,
  gRPC client streaming and a broker, then hand the sync vs async call to
  `dotnet-choose-communication-style`. The wire is rarely the bottleneck; one `SaveChangesAsync` per
  event is. Note bulk inserts, store-then-process and an idempotency key per event in the ADR.

Details: `references/rest.md`, `references/graphql.md`, `references/realtime.md`, `references/grpc.md`.

## Write the ADR

```markdown
# NNNN. <Decision as a statement>
**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD
## Context             clients, interactions with numbers, infrastructure, what exists, assumptions to confirm
## Options considered  the decision table + 1-2 lines per option
## Decision            per-client table: client / interaction | style | why | flips if
## Consequences        ### Positive / ### Negative
## Revisit when        measurable triggers + a review date
```

Rules:
- Path `docs/adr/NNNN-<slug>.md`, next free 4-digit number; create the folder if missing. Full template:
  `references/adr-template.md`. Example: `examples/0001-api-styles-for-shipment-tracking.md`.
- Every live-connection row states its scale-out plan (fan-out source, backplane, sticky sessions) and
  its auth on the connection.

## Hand off and stop

- Don't add endpoints, hubs, resolvers, `.proto` files, packages or `Program.cs` changes. The files in
  `examples/grpc/` are reference material for judging gRPC's cost; never copy them into the project.
- Next: `dotnet-add-feature` to build the chosen endpoints, SSE streams, hubs or services;
  `dotnet-choose-communication-style` for feeds between services; `dotnet-agents-md-setup` to record the
  chosen styles for future agent sessions. Once built, run `/security-review` on every stream and hub.

## Gotchas Claude gets wrong

1. **GraphQL for one SPA doing CRUD** because it is "flexible". Ask for client count, field divergence
   and calls per screen first.
2. **One style for every client.** The answer is per client and per interaction.
3. **SignalR for one-way updates.** If the client only listens, SSE does it over plain HTTP.
4. **Polling every 2 seconds.** 10,000 open pages make 5,000 requests per second to learn "no change".
5. **Forgetting SignalR scale-out.** 2+ instances need a backplane (Redis or Azure SignalR Service) and
   sticky sessions, Redis included, unless clients are WebSockets-only with `SkipNegotiation` or you use
   Azure SignalR Service (docs, checked Nov 2026).
6. **Assuming SSE scales for free.** No sticky sessions, but a change handled on instance A must reach
   viewers on instance B: every instance subscribes to Redis pub/sub or the broker. An in-process
   `Channel` works on one instance only. Pub/sub drops messages, so send the current state on every
   (re)connect.
7. **SSE behind a buffering proxy** or over HTTP/1.1 with many tabs (6 connections per origin). Turn
   buffering off, serve HTTP/2, one stream per page.
8. **`Authorization` header on `EventSource`.** Browsers can't set it on `EventSource` or WebSockets.
   Use cookies, a fetch-based SSE client, or a query-string token with URL logging at `Warning`.
9. **"Live updates on mobile" with SSE or SignalR alone.** Suspended apps lose the connection; use push
   notifications and re-sync on resume.
10. **gRPC for a browser-facing API.** Browsers need gRPC-Web or JSON transcoding; REST is simpler.
11. **gRPC without checking the path.** Plain-HTTP gRPC needs a Kestrel endpoint set to `Http2` only
    (`Http1AndHttp2` negotiates HTTP/2 through TLS); every proxy must pass HTTP/2; a TCP load balancer
    pins all calls to one instance.
12. **"2,000 events per second needs gRPC."** Batched REST is 20 requests per second. The real question
    is whether the sender needs an answer and what happens while the receiver is down.
13. **Treating a service-to-service event feed as an API-style question.** It is sync vs async first.
14. **Business logic and raw `IQueryable` in GraphQL resolvers.** Keep them thin over handlers
    (`QueryContext<T>`, `references/graphql.md`).
15. **Turning GraphQL limits off.** Hot Chocolate 16.7.5 blocks introspection outside Development and
    enforces cost limits (`MaxFieldCost` 1000) by default. Keep them; add a depth limit and `MaxPageSize`.
16. **Parallel GraphQL resolvers on one `DbContext`.** With an injected `DbContext` they run one after
    another; don't promise a speed-up.
17. **`/v2` for an additive change.** Add optional fields or endpoints; version only breaking changes.
18. **"Not real REST without HATEOAS."** Most APIs stop at Level 2, and that works.
19. **gRPC errors as HTTP codes.** gRPC uses `StatusCode` in `RpcException`; cancellation arrives as
    `StatusCode.Cancelled`, which crashed a `BackgroundService` in the sample until it was caught.
20. **Scaffolding after deciding.** This skill ends at the ADR.

## Files

- `references/rest.md`: maturity levels, naming, methods, status codes, versioning, Problem Details,
  OpenAPI, batching.
- `references/graphql.md`: when GraphQL pays, Hot Chocolate setup, thin resolvers with `QueryContext<T>`,
  15 vs 16 differences, security defaults, EF Core, schema in git.
- `references/realtime.md`: SSE vs SignalR vs WebSockets vs polling vs push notifications, SSE in
  production, SignalR scale-out and auth, mobile.
- `references/grpc.md`: when gRPC pays, contract rules, server and client rules, HTTP/2 path, load
  balancing, gRPC-Web, JSON transcoding, feeds between services.
- `references/adr-template.md`: the full ADR template with the per-client Decision table.
- `examples/0001-api-styles-for-shipment-tracking.md`: a sample ADR (REST, SSE, HTTP JSON for now).
- `examples/grpc/`: compiled gRPC sample (proto with a unary and a server-streaming call, service,
  `Program.cs` with REST next to gRPC, Kestrel endpoints, `AddGrpcClient` caller, stream watcher).
