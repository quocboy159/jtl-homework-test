---
name: dotnet-central-package-management
description: >
  Move a multi-project .NET solution to NuGet Central Package Management and shared build settings:
  Directory.Packages.props (PackageVersion, VersionOverride, transitive pinning, GlobalPackageReference for
  analyzers), Directory.Build.props (TargetFramework, Nullable, TreatWarningsAsErrors, AnalysisLevel,
  AnalysisMode, EnforceCodeStyleInBuild), nested files, test project overrides, NuGetAudit, and a rollout that
  resolves version conflicts first.
  USE FOR: "central package management", "Directory.Packages.props", "Directory.Build.props", "projects use
  different versions of the same package", "NU1008", "NU1010", "VersionOverride", "add analyzers to every
  project", "warnings as errors for the whole solution", "NuGetAudit".
  DO NOT USE FOR: target framework or major version upgrades (their own PR, after this), explaining a repo
  (dotnet-explain-codebase), AGENTS.md (dotnet-agents-md-setup), fixing code that analyzers flag
  (dotnet-clean-code-review), CI pipelines or Dockerfiles, security reviews (/security-review).
---

# Central Package Management and Directory.Build.props

Validated on .NET 10 SDK 10.0.401: a 4-project solution moved to the files in `examples/` restores, builds with
`-warnaserror` (0 warnings) and passes `dotnet test`. "Measured" facts come from that solution, not from docs.

## Check first

1. Read `AGENTS.md` / `CLAUDE.md`. Find the `.sln`/`.slnx`, `global.json`, `nuget.config`, `.editorconfig` and every
   `Directory.*` file (`find . -name 'Directory.*' -not -path '*/obj/*'`). Part of the work may be done.
2. If CPM is already on, look for leftovers: `Version=` on `PackageReference` (NU1008), `VersionOverride`
   without a reason, `ManagePackageVersionsCentrally` set in two files, analyzers as plain `PackageReference`.
3. Run the inventory (Step 1); read one csproj of each kind (web host, library, test). Keep target frameworks,
   major versions and existing analyzer settings unchanged in this PR.
4. If the repo matches the free modular monolith template, read `references/templates.md`.

## Where the files go

```
repo/
  global.json                 SDK pin (rollForward latestPatch)
  Directory.Build.props       shared properties for every project below it
  Directory.Packages.props    every package version, analyzers as GlobalPackageReference
  .editorconfig               rule severities, root = true
  src/...                     csproj files: Sdk, references, project-specific properties only
  tests/Directory.Build.props imports the root one, adds test settings and test packages
```

Rules:
- MSBuild walks up from each project folder and imports the first `Directory.Build.props` and `Directory.Packages.props`
  it finds. Solution location doesn't matter; a nested file hides the parent unless it imports it (Step 4).

## Step 1: inventory and resolve conflicts

```bash
bash examples/list-package-versions.sh .   # every package, version, file; child <Version>; conflicts
dotnet package list --format json | jq -r '[.projects[].frameworks[]?.topLevelPackages[]?
  | {id: (.id|ascii_downcase), v: .requestedVersion}] | group_by(.id)
  | map(select((map(.v)|unique|length) > 1))[] | "\(.[0].id): \(map(.v)|unique|join(" "))"'
```

Rules:
- Pick one version per package: the highest one already in the solution, not a newer release. Run the tests of
  the projects that had the lower one.
- A conflict on a shared framework package (`Microsoft.Extensions.*` in a web project) means: delete it (NU1510).
- Keep `PrivateAssets`, `IncludeAssets`, `Aliases`, `NoWarn` and conditions on the `PackageReference`. Only
  `Version` moves. Details: `references/migration.md`.

## Step 2: Directory.Packages.props

```xml
<PropertyGroup>
  <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  <CentralPackageTransitivePinningEnabled>false</CentralPackageTransitivePinningEnabled>
</PropertyGroup>
<ItemGroup>
  <GlobalPackageReference Include="Meziantou.Analyzer" Version="3.0.343" />
  <PackageVersion Include="Microsoft.EntityFrameworkCore" Version="10.0.15" />
</ItemGroup>
```

Rules:
- One `PackageVersion` per package, grouped by `Label`, sorted. Analyzers every project needs: `GlobalPackageReference`.
- `VersionOverride` is an exception: one project, one reason, a comment with the issue link and when to remove it.
- Transitive pinning stays off unless an app must lift a vulnerable transitive package (`references/cpm-features.md`).

## Step 3: Directory.Build.props

```xml
<PropertyGroup>
  <TargetFramework>net10.0</TargetFramework>
  <Nullable>enable</Nullable>
  <ImplicitUsings>enable</ImplicitUsings>
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  <AnalysisLevel>10.0</AnalysisLevel>
  <AnalysisMode>Recommended</AnalysisMode>
  <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  <GenerateDocumentationFile>true</GenerateDocumentationFile>
  <NoWarn>$(NoWarn);CS1591</NoWarn>
</PropertyGroup>
```

Rules:
- Move a property here only when every project shares the value; delete it from each csproj in the same commit.
  No `LangVersion` (net10.0 defaults to C# 14) unless a preview feature needs it.
- Pin `AnalysisLevel` to the TFM version (`latest` follows the SDK). `AnalysisMode` `Recommended` now, `All` later.
- `GenerateDocumentationFile` makes IDE0005 (unused usings) run on build; keep it on and silence CS1591.
  `CodeAnalysisTreatWarningsAsErrors` is redundant (measured). All defaults: `references/build-props.md`.

## Step 4: test projects

```xml
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))"
          Condition="'' != $([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
  <PropertyGroup>
    <IsPackable>false</IsPackable>
    <NoWarn>$(NoWarn);CA1707</NoWarn>
  </PropertyGroup>
</Project>
```

Rules:
- Select test projects by folder (`tests/`) or by name (`$(MSBuildProjectName.EndsWith('.Tests'))`), not by
  `$(IsTestProject)`: it is empty in `Directory.Build.props` (measured).
- Relax only rules test code breaks by design (CA1707 for underscore test names under `All`). Shared test packages
  (`<PackageReference Include="xunit.v3" />`) go here without versions, never in `GlobalPackageReference`.

## Step 5: NuGet audit

```xml
<NuGetAuditMode>all</NuGetAuditMode>
<NuGetAuditLevel>moderate</NuGetAuditLevel>
<NuGetAuditCodes>NU1900;NU1901;NU1902;NU1903;NU1904;NU1905</NuGetAuditCodes>
<WarningsAsErrors Condition="'$(AuditPipeline)' == 'true'">$(WarningsAsErrors);$(NuGetAuditCodes)</WarningsAsErrors>
<WarningsNotAsErrors Condition="'$(AuditPipeline)' != 'true'">$(WarningsNotAsErrors);$(NuGetAuditCodes)</WarningsNotAsErrors>
```

Rules:
- net10.0 already audits with mode `all` (net9.0: `direct`). Findings stay warnings; one CI step fails on them with
  `dotnet restore -p:AuditPipeline=true`. Updates, Dependabot, Renovate: `references/audit-and-updates.md`.

## Step 6: roll out

1. Commit 1: the inventory fixes (one version per package, removed redundant references). Build and test.
2. Commit 2: CPM only (`Directory.Packages.props`, versions removed). Same versions, so the restore graph is unchanged.
3. Commit 3: `Directory.Build.props` without the quality switches, test overrides, properties removed from csproj files.
4. Commit 4: `TreatWarningsAsErrors`, analysis settings and analyzers. Fix what it surfaces, or baseline it. Version bumps: later PRs.

Warnings as errors on an old repo surfaces existing warnings. Fix the cheap ones; list the rest once in
`Directory.Build.props` with an issue link (`WarningsNotAsErrors` keeps them visible, `NoWarn` hides them). Rule-wide
decisions go in `.editorconfig` (`dotnet_diagnostic.<id>.severity`). Never suppress silently.
After every commit: `dotnet restore`, `dotnet build -warnaserror`, `dotnet test`. Details: `references/migration.md`.

## Gotchas

1. **`Version` on a `PackageReference` under CPM** is NU1008; a reference with no `PackageVersion` is NU1010.
   Per-project versions use `VersionOverride`.
2. **A nested `Directory.Packages.props` hides the root one.** Without the import, CPM is off for that folder and
   restore fails with NU1015 (measured). Import the parent first, then `PackageVersion Update=`.
3. **Transitive pinning is off by default**: a `PackageVersion` for a package nobody references directly does nothing.
   On, pinned packages become direct dependencies of packed libraries, and pinning lower is NU1109 (measured).
4. **Analyzers as `PackageReference` with only `IncludeAssets`** (a common blog snippet) leak into your package's
   nuspec as dependencies (measured). Use `GlobalPackageReference`, or add `PrivateAssets="all"`.
5. **`GlobalPackageReference` plus a `PackageReference` for the same id** is NU1504. A project with
   `ManagePackageVersionsCentrally=false` gets no `GlobalPackageReference` at all (measured).
6. **`TargetFramework` in `Directory.Build.props` silently wins over `TargetFrameworks` in a csproj**: only net10.0 builds
   (measured). Multi-target projects need `<TargetFramework></TargetFramework>` next to `TargetFrameworks`.
7. **`$(TargetFramework)` and `$(IsTestProject)` are empty in `Directory.Build.props`.** Conditions on them never match.
    Use `Directory.Build.targets` or project name/folder conditions.
8. **A nested `Directory.Build.props` without the import** loses the root settings (NETSDK1013). Quoting the property
    function in its `Condition` (`'$([MSBuild]::GetPathOfFileAbove(...))' != ''`) is MSB4092 (measured): copy Step 4.
9. **`GenerateDocumentationFile=false` with IDE0005 as a warning** fails the build with
    `error EnableGenerateDocumentationFile` (measured). Keep it on in tests too.
10. **`TreatWarningsAsErrors` makes NU1901-NU1904 restore errors.** A published advisory breaks unrelated PRs.
    Use the `AuditPipeline` pattern from Step 5.
11. **NU1510 on .NET 10.** Package pruning flags direct references to packages the shared framework already has
    (`Microsoft.Extensions.Logging.Abstractions` in a web project). Remove the reference; don't `NoWarn` it.
12. **`dotnet package add X --version` with CPM rewrites the central version for every project**, including a downgrade
    (measured 12.2.0 to 12.1.0). Use `VersionOverride` on purpose or don't pass `--version`.
13. **`dotnet package update` with no arguments** tries the latest major (net11.0-only packages on a net10.0 repo),
    fails with NU1202 and updates nothing (measured). Name the packages.
14. **`dotnet package update --vulnerable` crashes when audit warnings are errors** ("Specified method is not
    supported", measured). `dotnet package list --vulnerable` exits 0 on findings: gate CI on the restore instead.
15. **Duplicate `PackageVersion` items are only a warning** (NU1506). Restore used the first one (measured). They
    appear after merges; with warnings as errors they fail restore.
16. **`AnalysisLevel` `latest`** turns new SDK rules on when the SDK moves; with warnings as errors that is a red build
    after a `global.json` bump. Pin the number and raise it with the target framework.
17. **Docker builds that copy only `*.csproj` before `dotnet restore`** fail with NU1015 or NETSDK1013 (measured).
    Copy the props files, `global.json` and `nuget.config` in the same layer.
18. **NU1507** appears with two or more HTTP package sources and no package source mapping. Add `packageSourceMapping`
    to `nuget.config`; a local folder feed doesn't trigger it (measured).

## Files

| File | Covers |
|---|---|
| `references/migration.md` | Inventory, conflict resolution, rewriting csproj files, commits, Docker and CI follow-ups |
| `references/cpm-features.md` | VersionOverride, transitive pinning trade-offs, GlobalPackageReference, nested files, per-TFM versions, NU codes |
| `references/build-props.md` | Every Directory.Build.props property with verified .NET 10 defaults, nesting, tests, warnings baseline, .editorconfig |
| `references/audit-and-updates.md` | NuGetAudit settings, CI audit step, suppressions, `dotnet package list/update`, Dependabot and Renovate |
| `references/templates.md` | Recipe for the free modular monolith template |
| `examples/Directory.Packages.props`, `examples/Directory.Build.props`, `examples/tests/Directory.Build.props` | The validated files |
| `examples/*.csproj`, `examples/global.json`, `examples/.editorconfig` | Project files after the move (and `Shipments.Api.before.csproj`), SDK pin, rule severities |
| `examples/list-package-versions.sh` | Inventory and conflict finder (bash, macOS and Linux) |
