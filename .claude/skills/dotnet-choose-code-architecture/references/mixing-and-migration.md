# Mixing styles, migration costs and split teams

## Choose per business area

A single style for every area is usually wrong somewhere: either the simple areas are over-built or the
volatile ones are under-structured. Decide per area (or per module in a modular monolith):

| Area shape | Style |
|---|---|
| Real rules plus integrations that get swapped | Rich Domain; ports and adapters at the churning edges |
| Feature-shaped change (a new use case every week or two) | Vertical slices |
| Forms-over-data (screens, filters, exports) | Thin slices with the DbContext in the endpoint, or layered if it already is |
| Same workflow, per-customer or per-partner logic | Plugin seam inside the area |
| One fact feeds many reactions | Events at that seam (see `dotnet-choose-communication-style`) |

Example for a logistics app:
- Carriers, warehouses, users, stock admin: thin slices, plain entities, DbContext in the endpoint.
- Shipments lifecycle and pricing: `Shipment` owns its status transitions; pricing lives in a domain
  service or value object fed by carrier contract data; handlers load, call, save, map.
- Carrier integrations: an adapter per carrier API in Infrastructure. Full ports and adapters only if there
  are several carriers and one has been replaced before.

## What must stay uniform

The people who read across areas (on-call, reviewers, new hires, agents) need these to be the same
everywhere. Styles may differ; conventions may not.
- Registration: every area plugs into the host the same way.
- One result type for expected errors, one error-to-HTTP mapping, one exception policy.
- Logging shape, tracing, correlation, metric names.
- Test frameworks, naming and locations. The test strategy may differ; the mechanics may not.
- Contract style between modules: records, versioning, event payload conventions.

"This area is simple" is a fit decision. "This area needs no tests" is a defect.

Write the per-area style down: a table in the ADR (area, style, why, what would change it), and one line
in the area's README or `AGENTS.md` so a newcomer knows the difference is on purpose.

## What changing your mind costs

Rough effort per module of moderate size, in engineer-weeks. A small module halves it; a tangled one doubles it.

| From \ To | Layered | Vertical slices | Clean / ports and adapters |
|---|---|---|---|
| Layered | - | Cheap (1-2) | Moderate (3-5) |
| Vertical slices | Cheap to moderate (2-3) | - | Moderate (2-4) |
| Clean / ports and adapters | Moderate (3-4) | Moderate (3-5) | - |

Why:
- Layered to slices is regrouping: the code per use case exists, it is just filed by layer. Move the
  endpoint, logic and data access of one use case into one folder, one use case at a time, between features.
- Ports and adapters to slices (or back) means removing or carving out interfaces; each has tests and
  registrations attached. Annoying, not dangerous.
- Lean VSA to Clean + VSA is moving `Entities/` and `Database/` into projects. Cheap if entities never used
  feature types.
- Event-driven workflows are much more expensive to adopt and to undo than any code layout. That is a
  communication decision, not a code-structure one.

Put the exit cost of the chosen option in the ADR. A cheap-exit option that scored second can beat an
expensive-exit option that scored first.

## Probe one module, don't restructure everything

When the table says "move", convert one module: the one with the loudest rot signals. Then measure for a
quarter: files and projects per PR, review time, defects in that area. If the numbers move, the next module
has a case with local evidence. If they don't, you spent 1-2 weeks instead of a quarter.

Migration rules for an existing app (describe them in the ADR, don't do them in this skill):
- Layered to slices: new use cases go into feature folders right away; existing ones move when touched.
- Repositories: stop adding new ones; new handlers use the DbContext; existing repositories go away when
  their last caller does.
- MediatR: new endpoints call handlers directly; pipeline behaviors become middleware or endpoint filters;
  existing requests convert when touched. Never mix both styles inside one slice.
- No big-bang branch that restructures the whole app while features keep landing on main.

## When the team disagrees

A split team usually means two options are close. Run it so the losing side still executes the decision:
1. Agree on criteria weights first, with the options off the table.
2. Ask each side to state the strongest case for the other side's option.
3. If the scores stay close, run a timeboxed spike: one real use case built both ways in a week, with
   measures agreed up front (files touched, test setup lines, time to make a follow-up change).
4. Record dissent in the ADR in the person's own words, plus the trigger that would prove them right
   (for example: "if pricing rules end up copied into 3+ handlers, revisit with full Clean Architecture").

When the requested option is a senior person's preference (a lead asking for 4 projects, repositories and
MediatR), treat it the same way: score it honestly, state what it would cost per feature, and write the
condition under which it would win.
