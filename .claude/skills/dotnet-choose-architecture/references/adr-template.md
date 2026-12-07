# ADR template

Save as `docs/adr/NNNN-<slug>.md`: the next free 4-digit number, a short kebab-case slug
(`0003-modular-monolith-with-label-rendering-function.md`). Create `docs/adr/` if it is missing. If the
repo already keeps ADRs in another folder or numbering scheme, follow it.

```markdown
# NNNN. <Decision as a statement>

**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD

## Context

- Facts with numbers, each marked measured or forecast: developers and teams, business areas,
  peak requests/s, spike shapes, deploy frequency and lead time, ops capabilities in place.
- Constraints: compliance, data residency, hosting, budget, launch date.
- What exists today (for an existing system) and what switching would cost.
- Assumptions to confirm (only while Status is Proposed):
  - [ ] Assumption 1
  - [ ] Assumption 2

## Options considered

| Criterion | Monolith | Modular monolith | Microservices |
|---|---|---|---|
| ... | ... | ... | ... |

- **Monolith**: 1-2 lines on why it wins or loses here.
- **Modular monolith**: 1-2 lines.
- **Microservices**: 1-2 lines, naming which triggers were checked and what the evidence showed.
- **Serverless carve-outs**: each candidate job and its result on the 4-signal test.
- **Event-driven workflows**: which workflows are event-coupled and which stay calls.

## Decision

One paragraph stating the decision, then the rules that make it real:
- System shape and boundary rules
- Edge carve-outs (which jobs, along which message contract)
- Events per workflow, and the outbox plus idempotent-consumer requirement on async links
- Cross-module workflows that must stay atomic, by name

## Consequences

**Positive**
- What the team gains, in concrete terms.

**Negative**
- What the team gives up or must now pay for, in concrete terms.

## Revisit when

- Measurable trigger 1 (reads like an alert: metric, threshold, duration)
- Measurable trigger 2
- Review date: YYYY-MM-DD (6-12 months out), even if no trigger fires.
```

## Writing rules

- Title is the decision, not the question: "Modular monolith with one serverless label job", not
  "Architecture choice".
- Status `Proposed` while any assumption is unconfirmed. `Accepted` only after the user confirms.
  When a later ADR replaces this one, set `Superseded by NNNN` and leave the text unchanged.
- Numbers over adjectives. "Peak 120 requests/s (forecast, 2,000 tenants)" beats "high load".
- Triggers read like alerts: "deploy queue p90 above 2 hours for 4 consecutive weeks after
  module-scoped CI shipped", "tracking ingest CPU above 10x the rest of the app for a month", "a second
  team owns Billing and blocks on shared releases more than twice a month". Vague triggers ("if things
  get worse") reopen nothing.
- Consequences list the bill, not just the benefits.

## The "not yet" variant

A decision not to adopt something now (microservices, a broker, functions) uses the same sections and
adds what makes a "no" durable:

- **Context: evidence reviewed.** The load curves, deploy-queue data and incident history that were
  examined, and what they showed, with dates. For greenfield: "no production evidence exists yet".
- **Decision: deferral period.** "We will not split services in the next 12 months", scoped and
  time-bound, never "never".
- **Decision: dissent.** Who proposed the rejected option, their strongest argument in its best form,
  and how it was weighed. Ask the dissenter to review the wording.
- **Revisit when: the dissenter's trigger.** The condition that would prove the dissent right, so the
  dissenter owns watching it instead of re-arguing it.
- **Review date.** A "no" without a review date hardens into "we don't do that here", quoted by people
  who never read the context.
