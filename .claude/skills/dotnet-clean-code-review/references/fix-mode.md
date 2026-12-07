# Fix mode

Fix mode runs after the report, only when the user asked for fixes. It fixes findings rule by rule and
proves each step with a build. It never makes the build green by hiding a finding.

## The loop

```bash
# 0. baseline (once): read the "Warning(s)" and "Error(s)" lines at the end
dotnet build <solution> -nologo --no-incremental
```

1. Baseline red before you touched anything: stop and report it. Don't fix someone else's red build
   under a "clean code" label.
2. Code rules 1 to 8, in order. Fix every finding of one rule, then build. The build must be as green
   as the baseline before you start the next rule. When one rewrite clears several rules at once
   (deleting a helper class removes its regions, flags and nesting), build once after it and name the
   rules it cleared.
3. Guardrails G1, G2, G3, G4, in order. Restore one guardrail, then build. Every new error is a
   finding the suppression was hiding: fix the code, rebuild, repeat until green, then move on.
4. Finish: `--no-incremental` build, the unit tests if the repo has a project that runs without Docker,
   and the G4 sweep over the diff (must show no new suppression). Print the checklist again with
   `FIXED`, `LEFT (<reason>)` or `PASS` per row.

Why code first: the code fixes remove most of what the suppressions hide, so restoring the guardrails
afterwards surfaces only the leftovers, and each build stays small enough to read.

## Never (each one is a G-finding you would be creating)

- Add or extend `<NoWarn>`, `<WarningsNotAsErrors>`, `-p:NoWarn`, `-nowarn`.
- Add `#pragma warning disable` (with or without an ID), `[SuppressMessage]`, `GlobalSuppressions.cs`,
  `#nullable disable`, or a `!` to silence a nullable warning.
- Lower a severity in `.editorconfig` or a `.globalconfig`, add a folder section that lowers it, or mark
  hand-written code `generated_code = true`.
- Set `TreatWarningsAsErrors`, `EnforceCodeStyleInBuild` or `RunAnalyzers` to `false` anywhere, or pass
  them on the command line.
- Remove, unpin, downgrade or upgrade an analyzer package to change which rules fire.
- Add `VersionOverride`, or a `Version` on a `PackageReference`.
- Delete a test, a feature or a call site to make a warning disappear.

If the only way to green is one of these (a real false positive, a framework signature you cannot
change), stop fixing that item. Put it under "Needs a decision" with the exact diagnostic, why you
think it is a false positive, and the narrowest suppression the user could approve (a disable/restore
pair around one statement with a reason, or `[SuppressMessage(..., Justification = "...")]`). Don't
apply it.

## Scope and behavior

- Change only files in scope, plus the call sites, registrations and tests a fix forces you to touch.
- Keep behavior: same routes, same response shapes, same status codes, same DI lifetimes. If a fix
  would change a public contract (a route, a response record, a public type in a contracts or
  library project), ask first. Members of `internal` types are not contracts: fix them.
- `async void` to `async Task` is a behavior change by design: callers must now await it. Await it.
- Renames: update every reference (`rg -w <OldName> .`), file names included (`<NewName>.cs`).

## Recipes: code rules

| Rule | Before | After |
|---|---|---|
| 1 async void | `public async void SendNotification(Carrier carrier)` | `public async Task SendNotificationAsync(Carrier carrier, CancellationToken cancellationToken)` and `await` it at the call site |
| 1 suffix and token | `Task<List<Carrier>> GetActiveCarriers(CarriersDbContext db)` | `Task<List<Carrier>> GetActiveCarriersAsync(CarriersDbContext db, CancellationToken cancellationToken)`; pass the token to `ToListAsync(cancellationToken)` |
| 2 return type | `IEnumerable<CarrierResponse> MapCarriers(...)` returning a `List<CarrierResponse>` | `IReadOnlyList<CarrierResponse> MapCarriers(...)`; callers use `.Count`, not `Count()` |
| 3 bool flag | `Sync(carriers, true)` with `bool dryRun` | `PreviewSync(carriers)` and `Sync(carriers)`, or one method if every caller passes the same value |
| 4 Manager name | `CarrierSyncManager` | Name the job (`CarrierRateImporter`), or move private methods into the handler that is their only caller |
| 5 #region | `#region Formatting` ... `#endregion` | Delete both lines; split the class if it is still too long to read |
| 6 single implementation | `IRateCalculator` + `RateCalculator`, `AddScoped<IRateCalculator, RateCalculator>()` | Delete the interface, inject `RateCalculator`, register `AddScoped<RateCalculator>()`, or make it static if it holds no state |
| 7 inheritance chain | `BaseNotifier` -> `EmailNotifier` -> `CarrierEmailNotifier` | One class (`CarrierEmailNotifier`) with what is actually used; delete members nobody reads |
| 8 nesting | three nested `if`s in a loop | Guard clauses with `continue`, or a `Where` filter, then one `if` |
| 8 magic number | `carrier.Rating >= 4` | `carrier.Rating >= PreferredCarrierMinRating`; compare enums by member, never `(int)status == 2` |
| 8 else after return | `if (x) { return a; } else { return b; }` | `if (x) { return a; }` then `return b;` |

Delegating to the house conventions beats inventing new ones: if the feature folder has a
`<UseCase>.Mapping.cs` or `Shared/` folder, move extracted code there instead of a new file type.

## Recipes: guardrails

| Check | Fix |
|---|---|
| G1 override (`<TreatWarningsAsErrors>false</TreatWarningsAsErrors>` in a project) | Delete the line. Build that project; fix what it reports |
| G1 missing solution setting | Add it to `Directory.Build.props` only if the user agreed: turning a guardrail on can fail the build on old code. Otherwise list it under Suggestions |
| G2 `.editorconfig` downgrade added by the diff | Delete the line (and an empty section header it leaves). Build; fix what the rule now reports |
| G2 analyzer removed, unpinned or `ExcludeAssets analyzers` | Restore the reference and the exact pinned version from the base commit |
| G3 `Version` on `PackageReference` or `VersionOverride` | Move the version to `Directory.Packages.props` (one line), drop it from the project |
| G3 unused `PackageVersion` | Delete the line |
| G3 license-changed package in use | Don't change it. "Needs a decision" with the version and the alternatives (stay on the last open-source major, replace it, or buy) |
| G4 `NoWarn` IDs | Delete the IDs the diff added (keep `$(NoWarn);` and pre-existing IDs). Build; each error is a finding: fix the code |
| G4 bare `#pragma warning disable` | Delete it. Build; fix what appears |
| G4 `[SuppressMessage]` without `Justification` | Fix the code and delete the attribute; if it is a real false positive, "Needs a decision" |

## Diagnostics you will meet when a suppression comes off

Seen on the vertical-slices template (Sonar 10.28, Roslynator 4.15, Meziantou 2.0.295). Each one maps to
a review rule; fix the code, not the ID.

| ID | Says | Code fix | Rule |
|---|---|---|---|
| `S3168` | Return `Task` instead (async void) | `async Task`, await at the call site | 1 |
| `S1066`, `RCS1061` | Merge nested `if` | Guard clauses or one combined condition | 8 nesting |
| `RCS1211` | Remove unnecessary `else` | Drop the `else` after `return` | 8 else |
| `RCS1189` | Add region name to `#endregion` | Delete the region | 5 |
| `CA1307` | `string.Contains(char)` has a `StringComparison` overload | `Contains(':', StringComparison.Ordinal)` | 8 |
| `S2325` | Make the method `static` | Make it static, or remove the class it lives in (rule 7) | 7 |
| `CA2016` | Forward the `CancellationToken` | Pass the token you now accept | 1 |
| `IDE0060`, `RCS1163` | Unused parameter | You added a token and didn't pass it on | 1 |

## Report after fixing

```markdown
## Fixes
| Check | Result | Files |
|---|---|---|
| 1. async void / Async suffix / CancellationToken | FIXED | CarrierRateImporter.cs, SyncCarriers.Handler.cs |
| 6. Single-implementation interfaces | FIXED | removed IRateCalculator.cs; DependencyInjection.cs |
| G3. Central Package Management | LEFT (needs a decision) | MediatR 13.1.0 is used by two handlers |
| G4. Suppressions | FIXED | Core.csproj (3 NoWarn IDs removed) |

Build: `dotnet build src/NetProjectTemplate.slnx --no-incremental` -> 0 warnings, 0 errors (baseline: 0/0)
New suppressions in the diff: none (G4 sweep re-run)
```
