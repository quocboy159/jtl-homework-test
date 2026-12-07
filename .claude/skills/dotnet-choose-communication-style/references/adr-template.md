# ADR template

Write the ADR to `docs/adr/NNNN-<slug>.md`: the next free 4-digit number, a short kebab-case slug.
Create the folder if it is missing. If the repo already keeps ADRs elsewhere or in another format
(MADR, `doc/architecture/decisions/`), follow its location and numbering and keep these sections.

Rules:
- The title states the decision, not the topic ("Sync stock check, events behind it", not
  "Communication").
- Context holds facts with numbers. Assumptions you made without an answer go in "Assumptions to
  confirm", and the Status stays `Proposed` until the user confirms them.
- Options considered shows the decision table, weighted by the user's answers. Say which criteria don't
  discriminate here.
- The Decision includes the edge matrix: every edge appears once, with a ruling and a number.
- Gaps found in code (dual writes, consumers without dedup, swallowed failures) go in Context and come
  back as requirements in the Decision. Don't fix them in this task.
- "Revisit when" has measurable triggers and a review date. A "not yet" decision (for example "no
  broker for now") uses the same sections and states how long the deferral lasts.

```markdown
# NNNN. <Decision as a statement>

**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD

## Context

- What exists today: services or modules, the edges found in code, broker and library, tracing,
  DLQ alerts, on-call. Numbers: calls per minute at peak, volumes, team size.
- What is changing and why now.
- Gaps found in code:
  - Dual write: `<file>` saves and then publishes `<Event>` with no outbox.
  - Consumer `<name>` dedupes with check-then-insert and no unique index / logs and drops failures.
- Constraints: team, operations, budget, compliance (PII).

### Assumptions to confirm

- <Assumption>. Used because <reason or evidence from the code>.

## Options considered

| Option | User-facing latency | Availability of the main flow | Consistency | Standing cost | Fits here? |
|---|---|---|---|---|---|
| A. ... | | | | | |
| B. ... | | | | | |
| C. ... | | | | | |

- **A. ...:** 1-2 lines on why it fits or doesn't.
- Criteria that don't discriminate here: ...

## Decision

<One paragraph with the rule we apply, for example: sync at the user-facing boundary, events behind
it, decided per edge.>

### Edge matrix

| # | Edge (caller → callee: operation) | Ruling | Contract | Transport | Budget | Dominant question | Owner |
|---|---|---|---|---|---|---|---|
| 1 | | Sync / Async / In-process | Command / Event / Query | | Latency bound or staleness | Blocked / Staleness / Blast radius / Volume | |

### Requirements on every async edge

- Outbox for every publish. Today: <gaps>. Required before: <milestone>.
- Idempotent consumers, each with a delivered-twice test. Dedup key per consumer: <list>.
- DLQ per consumer with an owner and an alert threshold.
- Staleness budget per flow with an end-to-end lag alert.
- Payload rules: <what each event carries; PII policy>.
- Workflow owner and watchdog: <who is paged when the flow stalls>.

### Failure budgets (edges that move money or stock)

| Edge | Duplicate | Reorder | Loss | Poison | Lag |
|---|---|---|---|---|---|

## Consequences

### Positive

- ...

### Negative

- ... (include the standing async tax and the work the requirements create)

## Revisit when

- <Measurable trigger, for example "rejected stock decreases exceed 5 per week">.
- <Measurable trigger>.
- Review date: YYYY-MM-DD.
```
