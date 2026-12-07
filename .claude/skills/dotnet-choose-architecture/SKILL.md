---
name: dotnet-choose-architecture
description: >
  Choose the system architecture for a .NET product: monolith, modular monolith or microservices, plus
  where serverless functions and event-driven workflows fit. Interviews the team first (teams, load,
  consistency, ops, deploys), scores the options in a decision table, checks each extraction trigger
  against evidence and a one-time plus forever cost model, runs a 4-signal serverless test, requires
  outbox and idempotent consumers on async links, and writes an ADR with measurable flip conditions to
  docs/adr/NNNN-<slug>.md, including "not yet" decisions.
  USE FOR: "monolith or microservices?", "should we split into microservices", "modular monolith vs
  microservices", "which architecture for our SaaS", "should this be serverless", "when should we
  extract a service", "our CTO wants microservices".
  DO NOT USE FOR: code structure inside one app (use dotnet-choose-code-architecture), databases
  (dotnet-choose-database), sync vs async per call (dotnet-choose-communication-style), API style
  (dotnet-choose-api-style).
---

# Choose the System Architecture

Decision skill: the output is a recommendation and an ADR, never code. Not tied to a .NET version.
`examples/0001-modular-monolith-for-logistics-saas.md` is a complete ADR written with this flow.

## Check first

```text
1. AGENTS.md / CLAUDE.md: conventions and constraints already decided
2. The solution: host projects (deployables), DbContexts, schemas, module or domain folders
3. docs/adr/ (or the repo's ADR folder): next free number, earlier decisions this one replaces
```

Rules:
- Existing code: state what is there before asking. One deployable or many, one database or many,
  boundaries enforced (project references, architecture tests) or only folders, and what switching costs.
- Already running services: ask the 5 distributed-monolith questions (`references/options.md`). Two or
  more "yes" answers point toward merging services back, not splitting further.
- Hosting (Kubernetes, App Service), brokers and meshes are not this decision. Tooling follows it.

## 1. Interview first

One message. Each question says why it changes the answer.

```text
1. People: developers and teams now and in 12-18 months? How many teams must deploy on their own
   schedule? (Microservices pay off when several teams block each other. One team gains nothing.)
2. Domain: which business areas (Orders, Shipments, Carriers, Stocks, Billing)? How sure are the
   boundaries? (Boundaries are cheap to move inside one app, expensive across a network.)
3. Load: peak users and requests/s now and in 12 months, measured or forecast? Any area with another
   shape (10x spikes, GPU, streaming)? (Only load that diverges by area needs separate scaling.)
4. Consistency: which workflows must commit atomically across areas? (They stay in one transaction.)
5. Ops: per-service CI/CD, containers, distributed tracing, a broker, on-call already in place?
   (Every service needs all of them on day one.)
6. Deploys: how often, and where does lead time go: queue, build or verification? (Usually a pipeline fix.)
7. Hard constraints: compliance, data residency, on-prem, cloud commitment, budget, launch date.
8. Greenfield or existing? If existing: the measured pain, with numbers.
```

Rules:
- No recommendation in this message. Wait for answers. If nobody can answer (non-interactive run, "just
  pick", "proceed with your assumptions"): list the questions anyway, answer each with a line starting
  `Assumption:`, then continue. The ADR gets Status `Proposed` and an "Assumptions to confirm" list.
- Mark every number measured or forecast. A forecast sets a revisit threshold; it never validates a trigger.

## 2. Score the options

| Criterion | Monolith | Modular monolith | Microservices | Serverless | Event-driven |
|---|---|---|---|---|---|
| What it is here | One app, boundaries by convention | One app, enforced modules, schema per module | One deployable and database per service | Edge carve-out, not a system shape | Per-workflow choice, not a conversion |
| Team fit | 1 small team | 1 to several teams | Several teams on different schedules | Any, needs ops habits | Any |
| Consistency | Transactions | Transactions | Sagas, eventual | Retries, no shared transaction | Eventual inside the flow |
| Ops cost | Lowest | Low | High: platform work, N pipelines, N on-call | Second pipeline, IAM, dead letters | Broker, idempotency, tracing |
| Scaling | Scale the app out | Scale out; 10-20 instances is fine | Per service | Pay per spike | Buffers volume mismatch |
| Reversibility | Easy | Modules extract later | Hard to merge back | Job comes back in a sprint | Hardest to back out |
| Verdict | Small, short-lived apps | Default | Only with a validated trigger | 1-3 qualifying jobs | Fan-out, audit, volatile tails |

Rules:
- Pick the system shape from the first three columns. Decide serverless and events per job (step 4).
- Weight criteria by the answers (one team: team fit and ops cost dominate). Short words, no 1-10 scores.
- Say which criteria don't discriminate (single-request latency, code quality at typical SaaS volumes).
- Plain monolith only for one small team, a small domain and a short life.

## 3. Check every extraction trigger against evidence

| Trigger | Real when (production evidence) | Fashion tell |
|---|---|---|
| Independent deploys | Queue data shows this area's releases blocked by unrelated changes, after pipeline fixes | "We'd move faster with our own service" |
| Differential scaling | Load diverges 10x+ on a different axis, and recent scaling events came from this area | "It will need to scale" |
| Team autonomy | Several teams block each other for weeks, after ownership was aligned | One team, or a reorg fixes it |
| Fault isolation | Postmortems show this area taking others down, after bulkheads and queues | An outage that never happened |
| Technology fit | The platform can't run the workload (GPU, stream processing), with a measured cost | The résumé is the requirement |

Rules:
- Extract only with all four: one named trigger, 2+ weeks of production data, the cheaper remedy tried
  or ruled out with a reason, and a filled cost model (`references/cost-model.md`).
- Greenfield has no production evidence, so no trigger can be validated yet. Answer with a modular
  monolith plus the measurable conditions that reopen the decision.
- Not triggers: "we might need to scale someday", "our monolith is slow" (queries, indexes, sync calls
  that should be async), "teams can work independently later".
- Convert forecasts to peak requests/s first. A stateless ASP.NET Core app runs at 10-20 instances
  behind a load balancer; the database write primary is the usual first limit, and splitting services
  does not remove it. Look-alikes and their cheaper fixes: `references/extraction-triggers.md`.

## 4. Carve the edges, pick events per workflow

```text
A job may move to serverless functions only with all 4 signals:
1. Spiky: peak/median load 10:1 or more
2. Off the request path: nobody holds an HTTP request open waiting for it
3. Stateless per call: input in, artifact out; no in-memory state, no reads of the app's tables
4. Retryable: failure means "run it again", never "roll back the order"
```

Rules:
- Expect 1-3 qualifying jobs (document rendering, bulk imports). Then run the size check (peak items
  x CPU time each) and price the carve-out (`references/serverless-and-events.md`).
- Cut along a message contract: the app records "label requested" in its outbox, the function renders
  and stores the file, then reports "label rendered". Never let the function query the app's tables.
- Events earn their place for fan-out, audit-shaped records and a volatile tail behind a stable flow.
  If the emitter needs the outcome to continue, it is a call. Inside one app, events are in-process.
- Every async link (an event whose reaction must not be lost, a queue message, a broker message)
  requires an outbox row written in the same transaction as the state change, and idempotent
  consumers (delivery is at-least-once). Flag save-then-publish code as a dual write.

## 5. Recommend

```text
Default when no trigger is validated: modular monolith with enforced boundaries
- One deployable; one module per business area (Orders, Shipments, Carriers, Stocks, Billing)
- Each module owns its schema and DbContext; no module reads or joins another module's tables
- Modules talk only through a public contract project (interface + DTOs) or in-process events
- Cross-module atomic workflows listed by name in the ADR (the hardest seams to extract later)
- Boundaries enforced by project references and architecture tests, not by folder names
```

Rules:
- State what you give up: independent deploys and scaling per area, fault isolation between areas.
- Flip conditions must be checkable on a dashboard: "deploy queue p90 above 2 hours for 4 weeks after
  module-scoped CI", not "if things get worse".
- One validated trigger: extract that one module only (`references/extraction-path.md`).
- The modular-monolith template layout (`Modules.<Name>.Domain`, `.Features`, `.Infrastructure`,
  `.PublicApi`, plus an architecture-test project) already matches the default.

## 6. Write the ADR

```markdown
# NNNN. <Decision as a statement>
**Status:** Proposed | Accepted | Superseded by NNNN
**Date:** YYYY-MM-DD
## Context             facts with numbers (measured or forecast), constraints, assumptions to confirm
## Options considered  the decision table plus 1-2 lines per option
## Decision            system shape, boundary rules, edge carve-outs, events per workflow
## Consequences        Positive / Negative
## Revisit when        measurable triggers plus a review date
```

Rules:
- `docs/adr/NNNN-<slug>.md`, next free 4-digit number; create the folder if missing. Follow the repo's
  own ADR folder and numbering if it has one. Write it even when nobody asked for an ADR.
- A "not yet" decision uses the same sections, plus the evidence reviewed, the deferral period and the
  dissent: the strongest argument for the rejected option, in its best form.
- `Accepted` only after the user confirms. Review date 6-12 months out. Template: `references/adr-template.md`.

## 7. Hand off and stop

- No projects, folders, services, Dockerfiles, Helm charts, pipelines or packages. The ADR is the output.
- Next: dotnet-choose-code-architecture (inside each module), dotnet-choose-communication-style (each
  edge), dotnet-choose-database, dotnet-agents-md-setup (boundary rules for agents), dotnet-add-feature.

## Gotchas Claude gets wrong

- Recommends microservices for one team of 3-10 "so it scales" or "so teams can work independently
  later". One team owns every service, pipeline and pager: no autonomy trigger.
- Treats "scale" as a trigger without load curves. When all areas peak together, scale the app out.
- Lists serverless and event-driven as whole-system options, or adds a broker on day one for module
  events. They sit on top of the system shape; in-process events need no broker.
- Counts only migration cost. The forever costs are bigger: a second on-call rotation (4-6 people),
  contract versioning, data sync pipelines, 1-5 ms and new failure modes per network hop.
- Designs services that share a database, deploy together or chain 3+ sync calls: a distributed monolith.
- Prescribes microservices for slow deploys. Measure queue, build and verification time, then fix the
  pipeline: module-scoped CI, flaky-test quarantine, caching, feature flags, merge queue.
- Recommends a modular monolith without the boundary rules. Without schema per module, public
  contracts and architecture tests it is a monolith with folders, and extraction later is a rewrite.
- Splits a path that must commit in one transaction (stock reservation + shipment, payment + order).
- Says "not now" without measurable triggers and a review date. "When we grow" reopens it every quarter.
- Puts Kubernetes, Kafka or a service mesh into the decision. A modular monolith runs on any host.
- Moves a job to functions because one signal fits, or lets the function read the app's tables.
- Publishes after `SaveChanges` without an outbox, or writes non-idempotent consumers. A crash between
  commit and publish loses the reaction; a redelivery runs it twice.
- Uses a growth forecast ("10x customers by 2028") as proof instead of a revisit threshold.
- Drops the dissent. Record the CTO's or lead's strongest argument and the trigger that proves it right.
- Proposes "a few services to start with" without a validated trigger for each one.
- Scaffolds a solution, service projects or deployment files after answering. Stop at the ADR.

## Files

- `references/options.md`: each shape, boundary rules, team-count arithmetic, distributed-monolith test.
- `references/extraction-triggers.md`: 5 triggers, burden of proof, 5 look-alikes, pipeline fixes first.
- `references/cost-model.md`: one-time vs forever ledger, latency tax, on-call, data sync, benefits.
- `references/serverless-and-events.md`: 4-signal test, size check, events per workflow, outbox rule.
- `references/extraction-path.md`: after a validated trigger: first candidate, strangler fig, gates.
- `references/adr-template.md`: the ADR template and the "not yet" variant.
- `examples/0001-modular-monolith-for-logistics-saas.md`: a full ADR for a two-squad logistics SaaS.
