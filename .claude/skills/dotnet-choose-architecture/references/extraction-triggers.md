# Extraction triggers: real or fashion

Every proposal to split a service names a trigger. Check its evidence. The question is never "are
microservices good". It is "is this trigger, on this running system, backed by production data".

## Diagnose the pain first

The same words ("we can't ship", "it doesn't scale", "we step on each other") describe three
different pains. Name the pain before naming a remedy.

| Pain | Check | Cheap cure | Architecture signal |
|---|---|---|---|
| Deploy contention | Where does lead time go: queue, build, verification? | Pipeline fixes (below) | Lockstep releases survive the pipeline fixes |
| Scaling pressure | Do per-area load curves diverge? | Scale the whole app out | 10x+ on a different axis |
| Team coupling | Does ownership match the module map? | Reassign ownership | Teams still blocked after realignment |

Collect two weeks of data before proposing anything: deploy-queue wait (p50 and p90), per-module CPU,
memory and I/O curves, the blast radius of the last 10 incidents, and cross-team review handoffs.
Anecdotes tell you where the frustration is; data tells you where the constraint is.

## The 5 triggers

**Independent deploys.** Real when deploy-queue data shows this module's releases blocked by unrelated
changes (queue wait trending up, one module's bug rolling back another team's release), and the
pipeline fixes below have been applied. Fashion tell: "we'd move faster with our own service", no
queue data.

**Differential scaling.** Real when per-module load curves diverge by 10x or more on a different axis,
and last quarter's scaling events came from this module. Example: carrier tracking ingest takes 3,000
webhook calls per second at peak and uses 90% of compute, while the Orders API serves a steady 50
requests per second; every scale-out last quarter was ingest-driven. Fashion tell: future tense ("this
will need to scale") with no curve.

**Team autonomy.** Real when several teams block each other on reviews or release windows week after
week, after ownership was aligned with the module map. Fashion tell: one team, or a symptom an
ownership change would remove.

**Fault isolation.** Real when postmortems show one module repeatedly taking down unrelated features,
and in-process containment (separate worker pools, rate limiters, queues, resource limits) was tried
or credibly ruled out. Fashion tell: fear of an outage that never happened, no postmortem attached.

**Technology fit.** Real when the workload is provably mismatched with the app's runtime: GPU
inference, high-throughput stream processing, a library that only runs on another platform, with a
measured cost of forcing it in-process. Fashion tell: "we want to try Go/Rust/Kafka".

## Burden of proof for an extraction proposal

Publish the bar so proposals arrive complete:

1. One named primary trigger. A proposal that needs all five usually has none.
2. Two weeks or more of production metrics: dashboards, not slides.
3. The cheaper remedy that was considered (index, ownership change, bulkhead, pipeline work) and why it
   fails.
4. The cost model from `cost-model.md`, both ledgers filled.

Real proposals speak in system vocabulary: our dashboards, our incidents, our queue. Fashion proposals
speak in pattern vocabulary: "best practice", "industry standard", "how Netflix does it". When the
argument's authority lives outside the system, ask for the inside numbers.

A fashion example: "stock lookups are slow, extract a Stocks service so it can scale". Profiling shows
an N+1 query and a missing index; Stocks load rises and falls with Orders; Stocks deploys fine. The
claimed trigger dissolves. Extraction would have shipped the same N+1 query over a network.

## 5 look-alike triggers and their cheaper fixes

| Looks like | Actually | Cheaper fix |
|---|---|---|
| "We need service boundaries" | Messy code inside sound modules, or a wrong module map | Refactor behind the existing contract; fix the module map in-process |
| "It doesn't scale" | Correlated load: every module peaks together | Scale the whole app out; fix the slow queries |
| "Team autonomy" | One team owns the whole system | Nothing to fix: there is no one to be autonomous from |
| "Isolation" for a hot path | A latency-critical path with checks that must commit together | Keep it in-process; add read models and module fences |
| "Conway's law says split" | Unclear ownership, blame-heavy postmortems, no on-call habits | Fix ownership and process first; distribution amplifies dysfunction |

Example of the hot-path case: placing an order reserves stock and creates the shipment in one
transaction, with a 300 ms budget. Splitting Stocks out puts network hops into that budget and turns
one transaction into a saga with compensations. No isolation benefit repays that.

These fixes are not stalling. Applied honestly, they push the real extraction decision out by years,
and when it comes, the cut follows seams that already proved stable. A refused extraction still gets
an ADR with the conditions that would reopen it.

## Deploy contention: fix the pipeline before splitting

Split lead time into three parts and measure each for two weeks:

- **Queue time**: waiting for a slot, waiting behind a red main.
- **Build time**: compile plus tests.
- **Verification time**: staging soak, manual checks, flaky-test reruns.

Typical finding: 25 merges a day, a 45-minute build, a 7-hour median lead time, 70% of it queue time
behind red mains and flaky reruns. Extraction would attack the 45 minutes; the pain is in the other
six hours.

Remedies, in the order they usually pay:

1. **Module-scoped CI**: build and test only the changed module and its dependents. A modular monolith
   knows which module a change touches.
2. **Flaky-test quarantine**: pull a flaky test out of the blocking suite the day it flakes; fix or
   delete weekly.
3. **Parallel builds and caching**: split test suites across runners, cache restores and compilation.
4. **Feature flags**: ship unfinished work dark so it stops holding the train.
5. **Merge queue and continuous deployment**: merges are tested against a green main and deployed one
   by one; scheduled release trains go away.

What survives these fixes is the real signal. Example: after the pipeline work, every module ships
within an hour except Customs declarations, whose releases need a 2-day certified verification that
applies only to its changes but holds the whole deployable. No pipeline trick removes a per-module
regulatory gate from a shared artifact. That is a validated independent-deploys trigger, with the
pipeline data as its evidence.
