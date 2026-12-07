# 0001. REST for every client, SSE for live tracking, HTTP JSON to the ETA service for now

**Status:** Proposed
**Date:** 2026-11-11

## Context

- The Shipments API creates and tracks shipments. A customer web app shows a tracking page that
  should update when a shipment's status changes. A back-office app manages shipments and carriers.
  Three carrier partners report status changes to us. Shipments calls an internal ETA service.
- Clients and interactions (estimates unless marked measured):
  - Customer React SPA: 1-2 API calls per screen. Tracking page: ~3,000 concurrent viewers at peak,
    one-way updates, a shipment changes status about 5 times over 2-4 days.
  - Back-office React app (same team, 15 users): lists with filters on 6-8 fields, sorting, paging.
  - Carrier partners (3 companies, their own release schedules): ~40 status updates per second at peak
    in total.
  - Shipments to ETA service: one call per tracking page load, ~150 calls per second at peak, budget
    80 ms p99; the ETA service answers in 12 ms p99 today (measured).
- Infrastructure: 3 API instances behind a managed L7 load balancer, Redis already used for output
  caching, no message broker in this service yet.
- Today: Minimal APIs with OpenAPI and Problem Details. No hubs, no GraphQL, no gRPC. The team (5
  developers) has no production experience with GraphQL or gRPC and used SignalR once.
- Proposal on the table: GraphQL for all clients and SignalR for live updates.

### Assumptions to confirm

- The load balancer allows long-lived HTTP responses (idle timeout of at least 2 minutes) and doesn't
  buffer `text/event-stream`.
- No mobile app is planned in the next 12 months.

## Options considered

| Criterion (weight) | REST | GraphQL | gRPC | SSE | SignalR | Polling |
|---|---|---|---|---|---|---|
| Fits clients we have (high) | All of them | 1 SPA + 1 admin, fields don't diverge | Internal only | Browser push | Browser push | All |
| Push direction (high, tracking) | n/a | Subscriptions over WebSockets | n/a | One-way, fits | Two-way, more than needed | Pull |
| Third parties can't upgrade (high, carriers) | OpenAPI, URI versions | Schema evolution, unfamiliar to partners | Needs their codegen | n/a | n/a | n/a |
| Scale-out on 3 instances (medium) | Stateless | Stateless; subscriptions need pub/sub | L7 or client balancing | Redis pub/sub fan-out | Backplane + sticky sessions | Stateless, 1,500 req/s at 2 s |
| Team experience (medium) | High | None | None | Low, small API | Some | High |
| HTTP caching (low) | Yes | No by default | No | n/a | n/a | `ETag` |

- **REST:** the only option every client handles, including partners. Screens make 1-2 calls, so
  over-fetching is not a measured problem.
- **GraphQL:** pays when 2+ clients need different fields or screens make 3+ calls. Neither is true;
  it would add schema governance, cost limits and a new skill set for one SPA.
- **gRPC:** fits the internal ETA call on paper, but 150 calls per second at 12 ms p99 is well inside
  the HTTP JSON budget.
- **SSE:** the tracking page only listens. Plain HTTP, browser reconnect with `Last-Event-ID`.
- **SignalR:** solves a two-way problem we don't have, and needs a backplane plus sticky sessions on 3
  instances.
- **Polling:** 3,000 viewers every 2 seconds is 1,500 requests per second for 5 changes over days.
- Criteria that don't discriminate here: raw throughput for client-facing calls (all options handle the
  load).

## Decision

| Client / interaction | Style | Why (with a number) | Flips if |
|---|---|---|---|
| Customer SPA: pages | REST, Minimal APIs, OpenAPI, Problem Details | 1 client, 1-2 calls per screen | A second frontend needs different fields on 3+ screens |
| Customer SPA: live tracking | SSE, `GET /api/shipments/{number}/events` | One-way, ~3,000 concurrent viewers | Customers must send messages back (support chat) -> SignalR |
| Back office | REST with filter, sort and page query parameters | 1 app, 15 users, 6-8 filter fields | Filters pass ~10 fields on several lists -> GraphQL for back office only |
| Carrier partners: status updates | REST, `/api/v1/...`, batched `POST` of up to 100 updates | Third parties, can't force upgrades | A partner needs push from us -> webhooks, separate ADR |
| Shipments to ETA service | HTTP JSON, typed `HttpClient`, 300 ms timeout | 150 calls/s, 12 ms p99 measured | > 1,000 calls/s or p99 over budget -> gRPC unary |
| Notifications needs status changes | Not an API-style question | Nobody waits for an answer | See the sync vs async decision (communication style ADR) |

- Not adopted now: GraphQL, gRPC, SignalR, raw WebSockets.
- SSE fan-out: every instance subscribes to a Redis pub/sub channel for status changes; events carry
  the status-history sequence as their id, and a reconnect replays missed changes from the history.
- SSE auth: cookie auth on the same site; the endpoint checks that the caller may see the shipment.
- Versioning: add optional fields and new endpoints first; `/api/v2` only for a breaking change, with a
  deprecation date sent to partners.

## Consequences

### Positive

- One style the whole team knows for every request/response client; partners get OpenAPI.
- Live tracking without a backplane, sticky sessions or a new client library.
- No new infrastructure: Redis is already there.

### Negative

- The SPA may over-fetch on a few screens; we accept that until it shows up in measurements.
- We own the SSE replay logic (status history lookup by sequence).
- If a support chat arrives, we add SignalR next to SSE and pay for its scale-out then.

## Revisit when

- A second frontend (for example a mobile app) needs different fields on 3+ screens -> evaluate
  GraphQL for those screens; mobile also needs push notifications for background updates.
- Concurrent tracking viewers pass 20,000 -> load test SSE connections per instance.
- ETA calls pass 1,000 per second or its p99 exceeds 80 ms because of serialization -> gRPC unary,
  after checking HTTP/2 inside the cluster.
- Review date: 2027-05-11.
