---
name: dotnet-explain-codebase
description: >
  Map an unfamiliar .NET solution into docs/architecture.md for humans: dotnet sln list, an evaluated
  ProjectReference graph as a GitHub-safe Mermaid diagram, target frameworks and packages, Program.cs
  composition (DI, middleware order, endpoints, startup work), architecture style from signals,
  how modules talk (PublicApi, in-process events, HTTP, messaging), DbContexts, config keys without
  values, one request traced end to end, background work, tests, a glossary and open
  questions. Every claim cites a file path.
  USE FOR: "explain this codebase", "how is this solution structured", "onboard me to this repo",
  "write docs/architecture.md", "draw the project dependency graph", "what architecture is this",
  "trace a request through the code".
  DO NOT USE FOR: AGENTS.md agent instructions (dotnet-agents-md-setup), what the architecture
  should be (dotnet-choose-code-architecture, dotnet-choose-architecture), quality review
  (dotnet-clean-code-review), adding features (dotnet-add-feature), security (/security-review).
---

# Explain a .NET Codebase

Read the code, run the cheap commands, write one human-readable map: `docs/architecture.md`.
The steps were run on a copy of the free ModularMonolith template (.NET 10,
SDK 10.0.401, PostgreSQL in Docker); `examples/architecture.md` is the result. Mermaid syntax was
rendered with Mermaid 10.9.3 and 11.4.1. "Measured" below means seen in those runs.

## Check first

1. Which question is asked?

| Question | Skill |
|---|---|
| "What is it, how does it work, where is X?" | this one |
| "What should it be?" / "Should we split into modules or services?" | dotnet-choose-code-architecture, dotnet-choose-architecture |
| "Is this code good?" | dotnet-clean-code-review |
| "Set the repo up for AI agents" | dotnet-agents-md-setup |

2. This skill vs dotnet-agents-md-setup: that skill writes a short `AGENTS.md` (under 100 lines) of
   rules and verified commands that agents load every session. This one writes a longer map for people
   (diagram, trace, glossary, open questions) that nobody loads automatically. Never merge the two;
   AGENTS.md may link to `docs/architecture.md` in one line.
3. Read what exists: `docs/architecture.md`, `README.md`, `AGENTS.md`/`CLAUDE.md`, `docs/adr/`. Treat
   every sentence as a claim to verify against code, not as a source.
4. Size the repo (`references/large-repos.md`). Over 30 projects: sample and say what you sampled.
5. Read-only. Write only `docs/architecture.md`. Don't refactor, rename, "fix" what you find, or commit.

## Step 1: Inventory

```bash
find . \( -name "*.sln" -o -name "*.slnx" -o -name "*.slnf" \) -not -path "*/bin/*"
dotnet sln App.slnx list                                       # .sln, .slnx and .slnf all work
cat global.json Directory.Build.props Directory.Packages.props 2>/dev/null
grep -rnE "<TargetFrameworks?>" --include='*.csproj' --include='*.props' .
dotnet package list --project App.slnx                         # SDK 10; SDK 9: dotnet list App.sln package
```

Rules:
- Pass the solution file to every command. Two solution files in one folder make `dotnet build` and
  `dotnet sln list` fail (measured: MSB1011, "Found more than one solution file").
- Versions come from `dotnet package list` or `Directory.Packages.props`, never from memory.
- Build once (`dotnet build App.slnx`) and note errors and warning counts. A build that fails is a
  finding; don't fix it.

## Step 2: Project graph

```bash
bash <skill-dir>/examples/project-graph.sh App.slnx > graph.md   # Mermaid edges, about 2 s for 13 projects
dotnet msbuild src/Api/Api.csproj -getItem:ProjectReference         # one project, evaluated
```

Rules:
- Use evaluated references. `dotnet list reference` / `dotnet reference list` read only the project file
  and miss references added in `Directory.Build.props` (measured).
- Group the generated edges by module or layer, add the database and runtime calls (dotted), keep
  labels as real project names. Rules that keep it rendering on GitHub: `references/mermaid-on-github.md`.
- Note direct vs transitive: a host that references one module's Infrastructure directly and others
  only through Features is worth one line.

## Step 3: Host composition

Open every host (`grep -rlE "WebApplication.CreateBuilder|Host.CreateApplicationBuilder" --include='*.cs' .`)
and write down, in file order:
- Service registrations, following each `Add<Module>()` extension one level down (DbContexts,
  handlers by assembly scan, validators, HTTP clients, hosted services, options).
- Work before `app.Run()`: migrations, seeding, cache warm-up, and in which environments it runs.
- Middleware in order, with its `if (app.Environment.IsDevelopment())` conditions.
- Endpoint mapping: `MapControllers`, `MapCarter`, `MapGroup`, an own `MapEndpoints`, gRPC, hubs.

## Step 4: Style and modules

Name a style only with 2+ signals and the paths that show them; mixed styles are normal ("modular
monolith with vertical slices in Shipments"). Signals and commands: `references/detection-signals.md`.

For every pair of modules or services that talk, record: caller, callee, mechanism (contract
interface, in-process event, HTTP, broker, shared table), sync or async, and the file. Read the event
publisher: in-process events run inside the request, and what happens on a handler failure decides
consistency (measured on the template: a failing handler is only logged, the request still returns 200).

## Step 5: Data, config, external dependencies

- Each DbContext: project, schema or database, main tables, migrations folder (where the
  `*ModelSnapshot.cs` is), who applies migrations and when.
- Connection strings by name only (`GetConnectionString("Postgres")`). Config keys with
  `jq -r 'paths(scalars) | join(":")' appsettings.json`. Never copy values.
- `docker-compose*.yml`, Aspire AppHost, `launchSettings.json`, `.http` env files: services and
  ports yes, credentials no.

## Step 6: Trace one request

Pick the write endpoint with the most dependencies (it usually crosses modules). Follow it:
route -> validation -> handler -> data access -> other modules or events -> response, one numbered
line per hop with the file path and the status codes. If the app runs locally (Docker for the database
only), send the request and the main error cases and mark the results "Measured". Otherwise mark
behavior read from code as such.

## Step 7: Background work and tests

- Background: `BackgroundService`, `IHostedService`, Quartz, Hangfire, message consumers, outbox
  processors. "None" only after the grep in `references/detection-signals.md` comes back empty.
- Tests: projects in and outside the solution (`find . -name "*Tests*.csproj"`), framework, kind,
  Docker needs, the command. Run them if they exist and note the result and time.

## Step 8: Write docs/architecture.md

Skeleton, line budget and evidence rules: `references/architecture-md-template.md`. Rules:
- 120 to 200 lines. One paragraph summary, read-and-run order, stack table, diagram + project table,
  style, communication, data, config, trace, background, tests, glossary, surprises, questions.
- Every claim names a path. Mark "Measured:" and "Guess:" explicitly.
- Glossary: domain terms as the code uses them (entities, enums, statuses, ids that are really names).
- "Things that surprise newcomers": facts only. "Questions I could not answer from code": each says
  what you checked.
- End with one line each to dotnet-clean-code-review (quality) and dotnet-choose-code-architecture
  ("what should it be").
- Existing doc: update changed lines, keep hand-written sections, list what you changed in your answer.

## Gotchas Claude gets wrong

1. **Uses `dotnet list reference` for the graph.** It reads the project file only; a reference from
   `Directory.Build.props` is missing (measured). `dotnet msbuild -getItem:ProjectReference` evaluates it.
2. **Omits the solution file.** With `.sln` and `.slnx` side by side (common after `dotnet sln migrate`),
   `dotnet build` fails with MSB1011 and `dotnet sln list` with "Found more than one solution file".
3. **Reads package versions from `PackageReference`.** Under central package management the version is
   in `Directory.Packages.props`. On SDK 9 and earlier `dotnet list package` needs a restore first;
   SDK 10 `dotnet package list` restores itself.
4. **Labels the style from folder or project names.** An `Application` project that references
   `Infrastructure` is not Clean Architecture. Cite references and code, 2+ signals.
5. **Calls in-process events "messaging".** No broker means the handlers run in the request. Say so,
   and say what a handler failure does (the template swallows it and returns 200, measured).
6. **Stops at `Program.cs`.** Registrations hide in `Add<Module>()` extensions, assembly scans,
   `IStartupFilter`, Aspire `ServiceDefaults`. Follow each `Add*` one level.
7. **Ignores environment conditions.** Swagger in Development only, migrations at startup in every
   environment: both matter to a reader. Copy the condition with the fact.
8. **Copies secrets.** `appsettings*.json`, `docker-compose.yml` environment, `launchSettings.json` and
   `.http` env files hold passwords and hosts. Write key and connection string names only.
9. **Claims "no tests" from the solution alone.** Test projects are sometimes outside the `.sln`.
   Search for `*Tests*.csproj` and `[Fact]`/`[Test]`/`[TestMethod]` before writing "none".
10. **Draws a Mermaid diagram GitHub can't render.** Unquoted `( )` in labels, a node called `end`, a
    subgraph id equal to a node id, and `A@{ shape: ... }` (fails on Mermaid 10.9.3) all break it;
    `List<T>` loses `<T>` (write `List#lt;T#gt;`). All measured.
11. **Draws 40 nodes.** Over about 25 projects, draw modules as nodes and keep projects in the table.
12. **Reads every file in a big repo.** The context fills before the map is written. Sample per
    `references/large-repos.md` and write what was sampled under the header.
13. **Mixes review into the map.** "Should use the outbox" is advice; "events run in the request, no
    outbox (`EventPublisher.cs`)" is a fact. Advice goes to dotnet-clean-code-review or a choose skill.
14. **Writes guesses as facts.** "Probably cached in Redis" without `AddStackExchangeRedisCache` in code
    is a guess: mark it "Guess:" or move it to the questions.
15. **Fixes what it finds.** A broken build, a wrong error code or a missing `UpdatedAt` stays as is;
    the doc reports it with a path.
16. **Trusts the README.** Old docs describe the architecture someone planned. Verify every sentence.

## Files

| File | Covers |
|---|---|
| `references/detection-signals.md` | Signals and grep commands: style, endpoints, handlers, communication, data, config, background work, tests |
| `references/architecture-md-template.md` | The doc skeleton, line budget, evidence markers, good vs bad lines, updating an existing doc |
| `references/mermaid-on-github.md` | Turning the graph into a readable diagram, syntax that renders on GitHub, how to check |
| `references/large-repos.md` | Full, sampled and scoped modes, what to always read, what to skip |
| `references/templates.md` | The free ModularMonolith template: layout, what the skill finds, commands |
| `examples/project-graph.sh` | Prints a Mermaid graph of evaluated project references for a solution |
| `examples/architecture.md` | The finished doc for the ModularMonolith template (200 lines) |
