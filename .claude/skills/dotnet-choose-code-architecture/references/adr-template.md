# ADR template

Write to `docs/adr/NNNN-<slug>.md`, where `NNNN` is the next free 4-digit number in the repo's ADR folder
(`0001` if none exist; create `docs/adr/` if missing). If the repo keeps ADRs elsewhere, follow its folder
and numbering. The slug is short kebab-case: `0003-code-architecture-clean-plus-vertical-slices.md`.

All 8 sections are required: Title, Status, Date, Context, Options considered, Decision, Consequences,
Revisit when. A "not yet" decision uses the same sections and states how long it is deferred.

```markdown
# NNNN. <The decision as a statement, e.g. "Use Clean Architecture with Vertical Slices for the shipping API">

## Status

Proposed | Accepted | Superseded by NNNN

## Date

YYYY-MM-DD

## Context

- Facts with numbers: team size and experience, business areas, which areas hold real rules, integrations,
  expected lifetime, test strategy, current layout (for an existing app: files/projects per feature).
- Constraints: deadlines, skills, what the team already runs well.
- What triggered the decision (new project, a proposal to restructure, pain in one module).

### Assumptions to confirm

- Only when answers were assumed. One line per assumption, phrased so the user can answer yes or no.

## Options considered

| Criterion | Weight | Option A | Option B | Option C |
|---|---|---|---|---|
| ... | High / Medium / Low | short words | short words | short words |

Criteria that don't discriminate here (and why): ...

- **Option A:** 1-2 lines: what it buys, what it costs for this team.
- **Option B:** ...
- **Option C:** ...

## Decision

- The chosen option, in one sentence.
- The style per area when it differs (area, style, one-line why).
- Positions with reasons: repositories over EF Core, MediatR, handler interfaces, rich vs plain entities.
- What stays uniform across areas.
- Dissent: who preferred what, in their words, and the trigger that would prove them right.

## Consequences

### Positive

- What gets easier, with the mechanism (fewer files per change, rules tested without a database, ...).

### Negative

- What you give up or pay (learning curve, more projects, EF Core types in the Features project, ...).
- Exit cost if this turns out wrong (cheap / moderate / expensive, rough weeks per module).

## Revisit when

- Measurable triggers, each one checkable from the repo or the team (counts, sizes, events).
- Review date: YYYY-MM-DD (3-6 months out).
```

Rules:
- Status is `Proposed` until the user confirms the assumptions or the decision; then `Accepted`.
- Short cell text, no 1-10 scores, no fake precision.
- An ADR is immutable once accepted. Change direction with a new ADR and set the old one's Status to
  `Superseded by NNNN`; don't rewrite the old text.
