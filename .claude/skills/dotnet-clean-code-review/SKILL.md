---
name: dotnet-clean-code-review
description: >
  Review C# code and the build guardrails around it; fix findings on request, never by
  suppressing. Code rules: async void, Async suffix and CancellationToken, specific return
  types, boolean flag parameters, Manager/Helper/Utils names, #region, single-implementation
  interfaces, deep inheritance, nesting, magic values. Guardrails agents quietly weaken:
  Directory.Build.props (Nullable, TreatWarningsAsErrors, AnalysisMode, EnforceCodeStyleInBuild),
  pinned analyzers, .editorconfig severities, Central Package Management (VersionOverride, unused or
  license-changed packages) and suppressions (NoWarn, #pragma, SuppressMessage).
  USE FOR: "review my changes", "clean code review", "is this code clean", "review this PR for
  quality", "fix the review findings", "why did the agent add NoWarn", "check our analyzer setup".
  DO NOT USE FOR: correctness bugs (/code-review), security (/security-review), EF Core performance
  (dotnet-efcore-performance-review), test coverage (dotnet-tests-review), new code
  (dotnet-add-feature).
---

# .NET Clean Code and Build Guardrails Review

Commands were run against the vertical-slices template (.NET 10, SDK 10.0.401, warnings as errors)
with planted code; `examples/Directory.Build.props` is copied unchanged from it, the other build
examples are trimmed from it.

Two halves on every run: 8 code rules that need a reader and 4 build guardrails (G1 to G4). Agents
reach a green build by fixing code or by weakening the build; this skill catches the second.

## Check first

1. **Mode.** Review only. Fix mode only when the user asked for fixes ("and fix them", "fix the
   findings"), and only after the report.
2. **Scope.** Named files or folders win. For "my changes", "this PR", "the diff", take every changed
   file, not only `.cs`. Plain git commands, one per call, so they run in restricted agent shells:

   ```bash
   git branch --show-current                  # the default branch (main)? then <base> = HEAD
   git merge-base HEAD origin/main            # a feature branch: <base> = this commit
   git diff --name-only <base>                # branch commits, staged and unstaged edits
   git ls-files --others --exclude-standard   # new files, one per line
   ```

   On the default branch the scope is uncommitted work only: mention unpushed commits, don't review
   them unasked. No diff at all: the whole repo; say so in the header.
3. **Build files.** `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, the solution:
   usually together in `src/`. Plus every `.csproj` in scope.
4. **Conventions.** Read `AGENTS.md`/`CLAUDE.md` for deliberate patterns. If the layout matches the
   vertical-slices, modular-monolith or microservices template, read `references/templates.md`.
5. **Tools.** `rg --version` shows `+pcre2`. End every rg command with a path (`.`); without one rg
   waits on stdin in an agent shell. No rg: `git grep -n -P --untracked -e '<pattern>' -- '*.cs'`.

## Process

1. **Sweep.** Run every command in `references/detection-commands.md` (rules 1 to 7) and
   `references/guardrails.md` (G1 to G4), in order, over the whole repo (`.`); then keep the hits in
   scope files. Exit 1 = no match = pass; exit 2 = broken command, fix and rerun. If loops, pipes or
   `mktemp` are blocked, use the single-command variants. Run it even for a small diff: D6, G3 and G4
   look outside the changed files, and every checklist row must come from a command you ran.
2. **Judgement.** Open every candidate: real finding, documented exception (drop it silently), or
   unsure (report it, say why). For rule 8 read `references/clean-code-rules.md` and every changed method.
3. **Build once.** Note the result and the warning count; a red build goes at the top of the report.
4. **Report** in the format below, before any fix, even when the user asked for fixes. Review mode
   ends here and changes nothing.

## The 8 code rules

| # | Rule | Fix |
|---|---|---|
| 1 | No `async void`; `Async` suffix; accept a `CancellationToken` and pass it on | `async Task`, rename, token last, forwarded to every async call |
| 2 | Return the most specific useful type (`IEnumerable<T>` over a list re-enumerates) | Materialize once, return `IReadOnlyList<T>` |
| 3 | No boolean flag parameters (`Send(order, true)`) | Two named methods, or an enum |
| 4 | No `Manager`, `Helper`, `Utils` class names | Name the one job, or move methods to their only caller |
| 5 | No `#region` | Delete the markers; split the class if it still needs them |
| 6 | No interface for a single implementation just for DI | Delete it, inject the class |
| 7 | Composition over inheritance; no 3-level chains you own | Flatten, or inject the shared part |
| 8 | Readability: names, nesting over 2 levels, `else` after `return`, magic values, more than 3 parameters, null collections, braces, comments | `references/clean-code-rules.md` |

Rules:
- Rules 1 to 3 cause bugs; 4 to 8 cost readability. Order findings by rule number.
- A suppression and the code it hides are two findings: the `NoWarn` entry for `S3168` is G4, the
  `async void` it hid is rule 1.

## The 4 guardrails

```xml
<Nullable>enable</Nullable>                   <!-- Directory.Build.props next to the solution -->
<AnalysisLevel>latest</AnalysisLevel>
<AnalysisMode>All</AnalysisMode>
<TreatWarningsAsErrors>true</TreatWarningsAsErrors>
<CodeAnalysisTreatWarningsAsErrors>true</CodeAnalysisTreatWarningsAsErrors>
<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
```

| Check | Finding when |
|---|---|
| G1 Build settings | A setting above is missing at solution level, or a `.csproj`, nested props file or CI script turns one off (`<TreatWarningsAsErrors>false</TreatWarningsAsErrors>`, `RunAnalyzers=false`) |
| G2 Analyzers and .editorconfig | Meziantou, Sonar or Roslynator removed, unpinned (`*`, ranges) or cut off (`ExcludeAssets`); a rule lowered to `none`/`silent`/`suggestion`, a nested `root = true`, or a `.globalconfig` |
| G3 Central Package Management | `Version` on a `PackageReference`, any `VersionOverride`, an unused or duplicate `PackageVersion`, a license-changed package |
| G4 Suppressions | New `NoWarn`/`WarningsNotAsErrors` IDs; `#pragma warning disable` with no ID, no restore or no reason; `[SuppressMessage]` without `Justification`; `#nullable disable`; clusters of `!` |

Rules:
- In diff scope, a guardrail finding is a line the diff added or changed; pre-existing items with a
  reason are team policy. Name what each suppressed ID checks: the list maps what the agent hid.
- License-changed packages (checked Nov 2026): FluentAssertions 8+, MediatR 13+, AutoMapper 15+ and
  MassTransit 9 are commercially licensed. Flag them under "Needs a decision"; never call them banned.

## Report format

```markdown
Scope: uncommitted changes (6 .cs files, 3 build files) | Mode: review | Layout: vertical-slices
Build: `dotnet build src/NetProjectTemplate.slnx` -> green, 0 warnings (3 IDs hidden by NoWarn)

## Findings
| # | File:Line | Check | Issue | Fix |
|---|---|---|---|---|
| 1 | Carriers/Features/SyncCarriers/CarrierSyncManager.cs:42 | 1 | `async void SendNotification`: exceptions crash the process | `async Task SendNotificationAsync(..., CancellationToken)`, awaited |
| 9 | Core/Core.csproj:7 | G4 | `NoWarn` adds S3168 (async void), CA2016 (token not forwarded), S1066 (nested ifs) | Remove the IDs, fix the code they hide |

## Checklist
| Check | Result |
|---|---|
| 1. async void / Async suffix / CancellationToken | 2 findings |
| ... one row per rule 2 to 8 ... | PASS or n findings |
| G1. Build settings | PASS |
| G2. Analyzers and .editorconfig | PASS |
| G3. Central Package Management | 1 finding |
| G4. Suppressions | 1 finding |

## Needs a decision
- MediatR 13.1.0 (Directory.Packages.props:24): commercial license since 13.0; the repo calls handlers directly.
```

Rules:
- Always 12 checklist rows, each `PASS` or `<n> findings`. A sweep cut short says so above the table;
  never `PASS` for a check that didn't run.
- Each finding has `file:line`; Issue and Fix are one short sentence each. Review mode ends with one
  line offering fix mode. Full example: `examples/review-report.md`.

## Fix mode

Only when asked. Recipes and the loop in detail: `references/fix-mode.md`.

1. Baseline: `dotnet build <solution> --no-incremental`. Red before you start: stop and report.
2. Code rules 1 to 8, one rule at a time. Build after each; it must stay as green as the baseline.
   When one rewrite clears several rules at once (a deleted helper class), build once after it and
   name the rules it cleared.
3. Guardrails G1 to G4, one at a time: restore the setting, delete the downgrade or suppression,
   build. Every new error is a finding that was hidden: fix the code until green, then move on.
4. Finish: `--no-incremental` build, unit tests that run without Docker, the G4 sweep over the diff
   (no new suppressions). The last message repeats the findings table and all 12 checklist rows as
   `FIXED`, `LEFT (<reason>)` or `PASS`, plus the build line: it is often the only part the user reads.

Rules:
- Never green the build with `NoWarn`, `#pragma`, `[SuppressMessage]`, a severity downgrade,
  `TreatWarningsAsErrors=false`, an analyzer bump or removal, or `VersionOverride`.
- Only a suppression would work (a real false positive)? Stop on that item, list it under "Needs a
  decision" with the narrowest suppression the user could approve, and don't apply it.
- Keep routes, response shapes and public contracts. Touch only scope files plus the call sites,
  registrations and tests a fix forces.

## Gotchas Claude gets wrong

1. **Keeps only `.cs` files in scope**, so the `NoWarn` in the `.csproj`, the `.editorconfig` line and
   the props change never get read. Guardrail edits live in build files.
2. **Takes new files from `git status --porcelain`**, which folds a new folder into one `?? dir/` line.
   Use `git ls-files --others --exclude-standard`.
3. **Looks for `Directory.Build.props` only at the repo root.** It usually sits next to the solution
   (`src/`). MSBuild uses the nearest one above each project and stops: a nested one that doesn't
   import its parent drops every solution setting below it.
4. **Trusts `Directory.Build.props` alone.** It is imported before the project body, so one
   `<TreatWarningsAsErrors>false</TreatWarningsAsErrors>` in a `.csproj` silently opts that project out.
5. **Treats a new `NoWarn` as housekeeping.** It means the build passed by hiding findings. Each ID is
   a finding, and the code it hides is another.
6. **Thinks `EnforceCodeStyleInBuild` enforces every IDE rule.** Only rules at `warning` or `error`
   fail the build. An async naming rule fails nothing until `dotnet_diagnostic.IDE1006.severity` is set.
7. **Shrugs at downgrading a rule that is already quiet.** S3776, S107, S138 and S1541 report nothing
   in SonarAnalyzer.CSharp 10.28 until a severity is set; `S3776.severity = none` still records intent
   to hide and survives the day someone turns it on.
8. **Accepts `VersionOverride` because it compiles.** Under CPM a `Version` on `PackageReference` is
   error NU1008, so agents reach for `VersionOverride`, which bypasses the central version.
9. **"Fixes" analyzer errors by bumping or unpinning the analyzer.** The `[x.y.z]` pins are on
   purpose: a new analyzer version adds rules and breaks a warnings-as-errors build with no code change.
10. **Flags every one-implementation interface.** `I<UseCase>Handler : IHandler` (reflection
    registration), markers, cross-module contracts, Domain abstractions implemented in Infrastructure,
    decorated interfaces and generated clients (Refit, gRPC) are not findings. Count implementing
    classes, not files that mention the name: consumers and the DI line push a real one past "2 files".
11. **Uses naive regexes**, which miss `Task<List<T>>`, primary constructors and base lists on the next
    line. Use the commands as written. A rule returning 200 rows found a bad pattern: narrow the glob.
12. **Flags `Handle` in `*Endpoint.cs`, framework overrides and test methods** for the Async suffix.
    They are exceptions by design.
13. **Reviews generated code.** `Migrations`, `obj`, `*.g.cs`, `*.Designer.cs` are out of scope,
    including their `#pragma` and `#nullable disable`. `= null!` on EF entity properties is accepted.
14. **In fix mode, swaps one suppression for a narrower one**: a `#pragma` around one line, a
    `SuppressMessage`, a folder section in `.editorconfig`. Fix the code or stop and ask.
15. **Counts warnings from an incremental build** (up-to-date projects don't re-report them; use
    `--no-incremental`), or writes temp files to a fixed `/tmp` path (parallel reviews collide; `mktemp`).

## Files

| File | Covers |
|---|---|
| `references/detection-commands.md` | Sweep commands for rules 1 to 7 (D1 to D7), scope filters, the false-positive catalogue |
| `references/guardrails.md` | G1 to G4: what to expect, commands, rules, hardening you can suggest |
| `references/clean-code-rules.md` | The 12 readability checks behind rule 8, with before and after code |
| `references/fix-mode.md` | The fix loop, forbidden moves, recipes per rule and guardrail, analyzer IDs you will meet |
| `references/templates.md` | The three starter templates: build settings, deliberate patterns, pre-existing baseline items |
| `examples/Directory.Build.props` | Solution-level settings and analyzer references (vertical-slices, unchanged) |
| `examples/Directory.Packages.props` | CPM switch and pinned analyzer versions (trimmed from vertical-slices) |
| `examples/.editorconfig` | Severities that make the build enforce style (trimmed from vertical-slices) |
| `examples/review-report.md` | A finished report and fix log from a test run on the vertical-slices template |
