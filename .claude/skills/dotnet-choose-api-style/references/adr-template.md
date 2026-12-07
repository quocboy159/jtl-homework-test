# ADR template

Write the ADR to `docs/adr/NNNN-<slug>.md`: the next free 4-digit number (`0001` when the folder is
empty) and a short kebab-case slug (`0003-api-styles-for-shipment-tracking.md`). Create `docs/adr/` if
it is missing. If the repo already keeps ADRs elsewhere or in another format, follow its location and
numbering and keep these 8 parts.

All 8 parts are required: Title, Status, Date, Context, Options considered, Decision, Consequences,
Revisit when. A "not yet" decision (for example "no GraphQL for now") uses the same parts and states
how long the deferral lasts.

```markdown
# NNNN. <Decision as a statement, e.g. "REST for clients, SSE for live tracking, batched REST for scans">

**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD

## Context

- What the system does, in 2-3 lines.
- Clients: every app that calls the API, who builds it, who controls its releases.
- Interactions per client, with numbers: calls per screen, requests or events per second at peak,
  concurrent viewers on live pages, payload sizes, latency budgets. Say which are measured and which
  are estimates.
- Infrastructure: HTTP/2 end to end or not, number of instances, Redis or a broker already there.
- What the repo uses today (Minimal APIs, controllers, OpenAPI, hubs, GraphQL, gRPC) and what switching
  would cost.
- Proposals on the table (for example "a colleague proposed GraphQL for everything plus SignalR").

### Assumptions to confirm

- Only when the user didn't answer the interview. One line per assumption. While this list is open,
  Status stays `Proposed`.

## Options considered

| Criterion (weight) | REST | GraphQL | gRPC | SSE | SignalR | Polling |
|---|---|---|---|---|---|---|
| ... | short cell text | | | | | |

- **REST:** 1-2 lines: why it fits or doesn't, for which client.
- **GraphQL:** ...
- Criteria that don't discriminate here: ...

## Decision

| Client / interaction | Style | Why (with a number) | Flips if |
|---|---|---|---|
| ... | ... | ... | ... |

- What is explicitly not adopted now (GraphQL, gRPC, SignalR) and why.
- Feeds between services: the provisional ruling and a pointer to the sync vs async decision.
- Scale-out and auth notes for every long-lived connection (fan-out source, sticky sessions, tokens).

## Consequences

### Positive

- ...

### Negative

- What the team gives up, and the work this decision creates (fan-out channel, replay store, versioning
  policy, ...).

## Revisit when

- Measurable triggers, each with a number and what it would lead to:
  "a second frontend needs different fields on 3+ screens -> evaluate GraphQL for those screens".
- A review date (for example 6 months from today).
```

Rules:
- Every client and every interaction appears once in the Decision table, with a style and a reason.
- Numbers over adjectives. "Faster" is not a reason; "2,000 events/s at peak, p99 budget 50 ms" is.
- Keep it to one or two pages. Link to load tests or spikes instead of pasting them.
