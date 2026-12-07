# ADR template

Write the ADR to `docs/adr/NNNN-<slug>.md`: the next free 4-digit number (`0001` when the folder is
empty), a short kebab-case slug of the decision. Create `docs/adr/` if it is missing. If the repo
already keeps ADRs elsewhere or in another format, follow that and keep these 8 parts.

All 8 parts are required: Title, Status, Date, Context, Options considered, Decision, Consequences,
Revisit when. A "not yet" decision (for example "no search engine for now") uses the same parts and
states how long the deferral lasts.

```markdown
# NNNN. <Decision as a statement, e.g. "Use managed PostgreSQL as the single system of record">

**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD

## Context

- What the system does, in 2-3 lines.
- Facts with numbers: top queries, reads/writes per second now and in 2 years, data size, p99 target,
  restore time target. Say which numbers are measured and which are estimates.
- Consistency per data type: what must be strong and atomic together, what can be eventual.
- Team and ops: team size, who owns database operations, cloud, licenses already owned.
- What the repo uses today and what switching would cost.
- Proposals on the table (for example "a teammate proposed MongoDB + Elasticsearch + Redis").

### Assumptions to confirm

- Only when the user didn't answer the interview. One line per assumption. While this list is open,
  Status stays `Proposed`.

## Options considered

| Criterion (weight) | Option A | Option B | Option C | Option D |
|---|---|---|---|---|
| ... | short cell text | | | |

- **Option A:** 1-2 lines: why it fits or doesn't.
- **Option B:** ...
- Criteria that don't discriminate here: ...

## Decision

- System of record: <engine, managed service>, for <data>.
- How the hard parts are modeled (for example varying attributes as `jsonb` with GIN indexes).
- What is explicitly not added now (cache, search engine, second database) and why.
- How any future projection is fed: outbox or CDC from the system of record, never a dual write.

## Consequences

### Positive

- ...

### Negative

- What the team gives up, and the work this decision creates (restore drill, index reviews, ...).

## Revisit when

- Measurable triggers, each with a number and what it would lead to:
  "listing search p99 > 300 ms at peak after index tuning -> evaluate a search engine fed by the outbox".
- A review date (for example 6 months from today).
```

Rules:
- Numbers over adjectives. "Scales better" is not a reason; "4,000 writes/s measured" is.
- Every engine in the Decision has an owner and a restore plan, or it is managed.
- Keep it to one or two pages. Link to benchmarks or spikes instead of pasting them.
