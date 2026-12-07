---
name: dotnet-agents-md-setup
description: >
  Scan a .NET repository and write a short AGENTS.md (under 100 lines) that coding agents read before
  changing code: what the app is, the project map and where new code goes, build, test, run and
  dotnet ef migration commands verified by running them, the conventions the code really follows with
  the feature folder to copy, the patterns it bans, and pointers to skills and /security-review. Adds a
  CLAUDE.md that imports it with @AGENTS.md, merges existing CLAUDE.md, copilot-instructions.md and
  Cursor rules instead of overwriting them, and keeps the file short and growing.
  USE FOR: "write AGENTS.md", "create CLAUDE.md", "set up this repo for AI agents", "onboard Claude,
  Codex, Copilot or Cursor", "the agent ignores our architecture", "/init made a huge CLAUDE.md",
  "update the agent instructions".
  DO NOT USE FOR: adding features (use dotnet-add-feature), coding standards that belong in
  .editorconfig or analyzers (dotnet-clean-code-review), step-by-step task recipes (write a skill),
  secrets or environment setup.
---

# Set Up AGENTS.md for a .NET Repository

Scan the repo, run every command, then write `AGENTS.md` plus a `CLAUDE.md` that imports it.
Tool facts were checked against the Claude Code, Codex, GitHub Copilot and Cursor docs in Nov 2026.
`examples/vertical-slices.AGENTS.md` is the AGENTS.md the vertical-slices template ships; its build, test
and migration commands were run on that template (.NET SDK 10.0.401, Docker on).

## Check first

1. Existing instruction files: `AGENTS.md` (root and nested), `CLAUDE.md`, `.claude/CLAUDE.md`,
   `CLAUDE.local.md`, `.github/copilot-instructions.md`, `.github/instructions/`, `.cursor/rules/`,
   `.cursorrules`. Read them all. Keep every owner rule that is still true, fix the ones the code
   contradicts and tell the user. Never overwrite a file you didn't read.
2. Build setup: the solution file (`.sln` or `.slnx`), `global.json`, `Directory.Build.props`,
   `Directory.Packages.props` (or each `.csproj` without central package management), `.editorconfig`
   (only to know what NOT to repeat).
3. Walk two features end to end in two different modules: endpoint, handler, validator, data access,
   errors, tests. Conventions come from this walk, not from the README.
4. `.gitignore` must ignore `.claude/settings.local.json`, not `.claude/`.
5. AGENTS.md exists and is short? Update the lines that changed; don't regenerate it.

## Which tools read which file (checked Nov 2026)

| Tool | Reads | Write |
|---|---|---|
| Claude Code | `CLAUDE.md`. `AGENTS.md` directly (v2.1.277+) only when no `CLAUDE.md`, `.claude/CLAUDE.md` or `CLAUDE.local.md` exists in the working dir or above | `CLAUDE.md` with `@AGENTS.md` |
| Codex | `AGENTS.override.md` or `AGENTS.md` per directory, repo root down to the working dir, concatenated (32 KiB default cap) | `AGENTS.md` |
| GitHub Copilot | `AGENTS.md`: cloud agent, code review, CLI, VS Code chat. Visual Studio and JetBrains chat: only `.github/copilot-instructions.md` and `.github/instructions/*.instructions.md` | see rules |
| Cursor | Root and nested `AGENTS.md`, plus `.cursor/rules/*.mdc` | nothing extra |

Rules:
- Default output: `AGENTS.md` (the facts) + `CLAUDE.md` (`@AGENTS.md` and Claude-only lines). The import
  works on older Claude Code versions too, survives a teammate's `CLAUDE.local.md`, never loads twice.
- `@AGENTS.md` must be bare text on its own line. Inside backticks or a code fence it is not an import.
- `.github/copilot-instructions.md` can't import files, and a link doesn't guarantee Copilot reads the
  target. Write it only if it exists or the team uses Copilot Chat in Visual Studio or JetBrains: then
  make it a copy of AGENTS.md whose first line names AGENTS.md as the source. An existing one for a VS
  Code-only team: cut it to Copilot-only lines, so chat doesn't get the rules twice.
- `.cursor/rules/`: keep; delete only lines that now duplicate or contradict AGENTS.md. Sources and
  details for all four tools: `references/agent-tools.md`.

## Step 1: Scan the code

```bash
ls *.sln *.slnx src/*.sln src/*.slnx 2>/dev/null
rg -n "PackageVersion Include" Directory.Packages.props src/Directory.Packages.props
rg -l "app\.Map(Get|Post|Put|Delete)|: ControllerBase|: Endpoint<" -g "*.cs" | head
rg -n "interface I\w+Handler|IRequestHandler<|: IHandler\b" -g "*.cs" | head
rg -n "class \w+DbContext\b|AddDbContext<" -g "*.cs"
rg -n "AbstractValidator<|AddValidatorsFromAssembly" -g "*.cs" | head
```

Rules:
- A convention goes in only if you saw it in 2+ features. Seen once: leave it out and tell the user.
  Split styles (`<UseCase>Endpoint` in 15 files, `<UseCase>ApiEndpoint` in 5): write the majority or neither.
- A ban goes in only if the package is absent from every package list. MediatR, AutoMapper, a message
  bus or repositories in use? Write how they are used, don't ban them.
- Write what the code does and name the folder to copy: "copy `Features/CreateShipment`", not "use
  vertical slices". Use the repo's real project and type names.
- Look for the facts agents get wrong: type visibility the DI scan needs, where routes, error codes and
  policy names live, which environment applies migrations, which environment the test host uses.
- All scan commands (endpoint style, Result type, auth, tests, module boundaries): `references/scan-commands.md`.

## Step 2: Run every command before you write it

```bash
dotnet build src/App.slnx -warnaserror --no-incremental     # a warm build hides warnings
dotnet test src/App.slnx                                    # Docker needed? how long?
dotnet test src/Tests/App.Tests.Unit                        # the fast, Docker-free subset
dotnet ef migrations add VerifyProbe --project src/Infrastructure --startup-project src/App.Host \
  --context OrdersDbContext --output-dir Orders/Database/Migrations
dotnet build src/App.slnx -warnaserror                      # does a generated migration pass the analyzers?
git status --short                                          # then delete the probe files, restore the snapshot
```

Rules:
- Copy-paste ready from the repo root, with the real solution file and project paths. `-warnaserror` only
  if the untouched build passes it with `--no-incremental`; otherwise the plain build plus a gotcha line
  ("N analyzer warnings today; add no new ones").
- Testcontainers in a test project: write "needs Docker running" next to `dotnet test`, and add the
  unit-test command that runs without Docker. Run both.
- `dotnet ef`: one line per DbContext when there are several, with `--project`, `--startup-project`,
  `--context` and the `--output-dir` of the existing migrations. Probe with a throwaway migration: next
  to the existing ones? Build still green? A failure on the generated file becomes a gotcha line ("new
  migrations: file-scoped namespace, or IDE0161 fails the build"). Then delete the new files and
  `git checkout` the snapshot; `migrations remove` builds first and fails while the probe breaks the build.
- Run: start the app (or Aspire AppHost), wait for "Now listening on" or the dashboard line, stop it.
  Write what it needs (Docker, an environment).
- A command you could not run goes in only as `(not verified: <reason>)`, and you tell the user.

## Step 3: Write AGENTS.md

```markdown
# AGENTS.md
<What the app is and does, 1-2 lines.>
## Stack          <.NET 10, EF Core 10 + PostgreSQL, FluentValidation, xUnit + Testcontainers>
## Project map    <where each kind of new code goes: endpoint, handler, entity, EF config, migration, test>
## Commands       <build, test (+Docker note), unit tests only, run, migrations add per DbContext>
## Conventions    <the feature folder to copy; endpoint, handler, Result and errors, validation, auth, data>
## Do not         <banned patterns that are really absent; module boundaries>
## Testing        <framework, mocks, assertions, naming pattern, which test project for what>
## Gotchas        <facts agents get wrong here; this section grows>
## More           <skills folder, /security-review>
```

Rules:
- Under 100 lines. Line budget per section and good vs bad lines: `references/agents-md-template.md`.
- Every line is checkable in a diff: a path, a type name, a command. "Write clean code" changes nothing.
- Map, commands and conventions first: rules at the bottom of a long file get ignored.
- Leave out: `.editorconfig` and analyzer rules the build enforces, framework knowledge, long code
  samples, history, dates, ticket numbers.
- Never copy: secrets, connection strings, hosts and ports, JWT keys and issuers, seeded passwords,
  absolute local paths, usernames.
- Step-by-step task recipes are skills. One line points to the skills folder.
- Nested `AGENTS.md` only in a module or service whose rules differ (another database, no EF migrations,
  message consumers). Under 30 lines, no repeats of the root file.

## Step 4: CLAUDE.md and the other files

```markdown
@AGENTS.md

## Claude Code only
- Project facts go in AGENTS.md; this file holds only Claude-specific lines.
- For a change that touches more than one module, show a short plan first: wait for approval in an
  interactive session; in a non-interactive run (`claude -p`), state the plan and continue.
```

Rules:
- Existing `CLAUDE.md` (often from `/init`): move its true project facts into AGENTS.md, put
  `@AGENTS.md` on the first line, keep only Claude-only lines below it. Cut what repeats the README.
- A sentence such as "read AGENTS.md first" is not an import; Claude may never open the file.
- `.gitignore`: replace an ignored `.claude/` with `.claude/settings.local.json`; add `CLAUDE.local.md`.

## Step 5: Check and hand over

- AGENTS.md under 100 lines (`wc -l`). Run each command copied out of it once more; `ls` every path it names.
- Search the new files for `password`, `secret`, `key`, `Server=`, `Host=`, `localhost:`, `/Users/`,
  `/home/`, `C:\`: nothing may match except the word in a rule.
- Tell the user: files written or merged, commands verified (time, Docker), conventions left out
  because seen once, anything marked not verified, and that nothing was committed.

## Keep it short and growing

- Add a line when an agent repeats a mistake twice; remove it once an analyzer, test or skill enforces it.
- New module, test project or solution rename: update the map and commands the same day.
- Over 100 lines: move module rules to a nested AGENTS.md, procedures to skills, then cut.

## Gotchas Claude gets wrong

1. **"Claude Code only reads CLAUDE.md" is outdated; "it reads AGENTS.md anyway" is wrong too.** It reads
   AGENTS.md directly only when no CLAUDE.md, `.claude/CLAUDE.md` or `CLAUDE.local.md` is on the path.
   One `/init` file or a personal `CLAUDE.local.md` hides AGENTS.md. The `@AGENTS.md` import fixes both.
2. **`/init` writes a long CLAUDE.md that repeats the README.** Move the facts to AGENTS.md, cut the rest.
3. **Conventions from training data.** "Handlers have no interfaces" while the repo registers
   `I<Feature>Handler : IHandler`; "Moq" while the tests use NSubstitute; a "Core" project that is
   called Features. Write what the code does and name the folder to copy.
4. **Unverified commands.** `.sln` vs `.slnx`; `dotnet ef` without `--context` when the startup project
   registers several DbContexts ("More than one DbContext was found"); tests that need Docker;
   `-warnaserror` checked on a warm build (0 warnings because nothing recompiled); a scaffolded
   migration the analyzers reject.
5. **Banning what the repo uses.** Check the packages before writing "no MediatR" or "no repositories".
6. **Copying `.editorconfig` and analyzer rules.** They cost tokens every session; the build already fails on them.
7. **Leaking values from appsettings.json.** Connection strings, JWT signing keys and issuers, seeded
   user passwords, OTLP and Seq hosts, plus absolute paths and usernames from the machine.
8. **Leaving out the facts agents get wrong.** Validators must be `public` when
   `AddValidatorsFromAssembly` registers them (it skips internal types by default); routes come from
   `RouteConsts`; error codes follow `"<Module>.<Name>"`; migrations run at startup only in Development.
9. **`.claude/` in `.gitignore`.** Teammates never get the skills.
10. **Vague rules.** "Follow SOLID" and "write clean code" change nothing. Every line must be checkable.
11. **Long files.** Over 100 lines, the rules at the bottom stop working. Cut before adding.
12. **Copying skill content into AGENTS.md.** Two places to update. Point to the skill.
13. **Trusting links.** "See AGENTS.md" in `copilot-instructions.md` doesn't make Copilot Chat in Visual
    Studio read it; `` `@AGENTS.md` `` in backticks doesn't import it in Claude Code.
14. **Rewriting the owner's file.** Merge, keep their rules, list every line you changed or removed.

## Files

| File | Covers |
|---|---|
| `references/agents-md-template.md` | The AGENTS.md skeleton, line budget per section, good vs bad lines |
| `references/scan-commands.md` | `rg`/`ls`/`dotnet` commands that detect stack, endpoints, handlers, Result, validation, data, auth, tests |
| `references/agent-tools.md` | How Claude Code, Codex, Copilot and Cursor load instruction files, with sources (checked Nov 2026) |
| `references/templates.md` | What AGENTS.md must state for the vertical-slices, modular-monolith and microservices templates |
| `examples/vertical-slices.AGENTS.md` | A finished AGENTS.md for the vertical-slices template (75 lines) |
| `examples/vertical-slices.CLAUDE.md` | The matching CLAUDE.md: `@AGENTS.md` plus two Claude-only lines |

The prefix is on purpose: a `CLAUDE.md` or `AGENTS.md` inside the skill folder would load as nested
instructions. In a repo they are `AGENTS.md` and `CLAUDE.md` at the root.
