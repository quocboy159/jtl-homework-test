# Build guardrails G1 to G4

The build is the cheapest reviewer you have: a rule it enforces is followed every time, by every agent.
That only holds while the build settings are intact. An agent that hits fifty analyzer errors has two
ways to green: fix the code, or weaken the build. These checks catch the second.

Run every block from the repository root. In diff scope, a guardrail finding is a line the diff added
or changed; the "what changed" commands show exactly those lines. In whole-repo scope, report what is
there, and mark items that predate the work as pre-existing in one row each.

## Find the build files

```bash
rg --files --hidden -g 'Directory.Build.props' -g 'Directory.Build.targets' -g 'Directory.Packages.props' \
  -g '.editorconfig' -g '*.globalconfig' -g '*.sln' -g '*.slnx' -g '!**/skills/**' -g '!**/node_modules/**' .
```

- Expect one `Directory.Build.props`, one `Directory.Packages.props` and one `.editorconfig` next to
  the solution (often `src/`). More than one of any is worth opening.
- `-g '!**/skills/**'` keeps this skill's own `examples/` out of the list.

What changed in build files (diff scope; `<base>` from "Check first", `HEAD` on the default branch):

```bash
git diff <base> -- '*.csproj' '*.props' '*.targets' '*.editorconfig' '*.globalconfig' '*.yml' '*.yaml' '*.sh' '*.ps1' '*.cmd' '*.bat'
git ls-files --others --exclude-standard -- '*.csproj' '*.props' '*.targets' '*.editorconfig' '*.globalconfig'
```

Every added `+` line in that output is a candidate for G1 to G4. A new untracked build file counts as
added in full.

## G1: build settings

Expected at solution level, in `Directory.Build.props`:

| Property | Value | Why |
|---|---|---|
| `Nullable` | `enable` | Null bugs become compiler warnings |
| `TreatWarningsAsErrors` | `true` | The agent cannot leave warnings behind; it must fix them to build |
| `AnalysisLevel` | `latest` | Newest built-in CA rules |
| `AnalysisMode` | `All` or `Recommended` | Turns the CA rules on |
| `CodeAnalysisTreatWarningsAsErrors` | `true` (or unset) | `false` lets CA warnings through even with the line above |
| `EnforceCodeStyleInBuild` | `true` | IDE rules (naming, braces, `var`) run in `dotnet build` and CI |

```bash
# what the solution level sets
rg -n "<(Nullable|TreatWarningsAsErrors|CodeAnalysisTreatWarningsAsErrors|AnalysisLevel|AnalysisMode|EnforceCodeStyleInBuild|ManagePackageVersionsCentrally)>" \
  -g 'Directory.Build.props' -g '!**/skills/**' .

# anything that turns a guardrail off, anywhere
rg -n -i -P "<(TreatWarningsAsErrors|CodeAnalysisTreatWarningsAsErrors|EnforceCodeStyleInBuild|RunAnalyzers|RunAnalyzersDuringBuild|EnableNETAnalyzers)>\s*false|<Nullable>\s*(disable|annotations|warnings)\s*<|<AnalysisMode>\s*(None|Minimum|Default)\s*<|<AnalysisLevel>[^<]*(none|minimum|default)\s*<|<WarningLevel>\s*[0-3]\s*<" \
  -g '*.csproj' -g '*.props' -g '*.targets' -g '!**/skills/**' .

# command-line overrides in CI and scripts
rg -n -i -P "TreatWarningsAsErrors=false|RunAnalyzers=false|-p:NoWarn|[-/]nowarn" \
  -g '*.yml' -g '*.yaml' -g '*.sh' -g '*.ps1' -g '*.cmd' -g '*.bat' -g 'Dockerfile*' -g '!**/skills/**' .
```

Rules:
- A missing row in the table is a finding against `Directory.Build.props` (whole-repo scope, or when
  the diff created the file).
- A `.csproj` setting wins over `Directory.Build.props` because the props file is imported first. One
  `<TreatWarningsAsErrors>false</TreatWarningsAsErrors>` in a project opts that project out silently.
- A nested `Directory.Build.props` stops MSBuild's upward search. Unless it imports the parent, every
  project below it loses the solution settings:
  `<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />`
- Repeating `<Nullable>enable</Nullable>` in a `.csproj` is harmless; only values that weaken count.

## G2: analyzers and .editorconfig

Analyzer packages, referenced for every project (in `Directory.Build.props`) and pinned in
`Directory.Packages.props`:

| Package | Catches |
|---|---|
| `Meziantou.Analyzer` | async misuse, missing `CancellationToken` forwarding, string comparison, API misuse |
| `SonarAnalyzer.CSharp` | code smells, nested ifs, async void (S3168), complexity, security hotspots |
| `Roslynator.Analyzers` | simplifications, redundant code, `#region` names, merged ifs |
| `xunit.analyzers` | wrong test attributes and assertions (test projects) |

```bash
rg -n -P "Include=\"(Meziantou\.Analyzer|SonarAnalyzer\.CSharp|Roslynator\.Analyzers|StyleCop\.Analyzers|xunit\.analyzers)\"" \
  -g '*.props' -g '*.csproj' -g '*.targets' -g '!**/skills/**' .
# floating versions and ranges
rg -n -P "<PackageVersion\s+Include=\"[^\"]+\"\s+Version=\"[^\"]*(\*|,\s*\)|\(|,)" -g 'Directory.Packages.props' .
# analyzer assets cut off
rg -n -U -P "<PackageReference\s+Include=\"[^\"]*Analyzer[^\"]*\"[^/]*?>(?:(?!</PackageReference>)[\s\S])*?(<ExcludeAssets>[^<]*analyzers|<IncludeAssets>(?![^<]*analyzers)[^<]*</IncludeAssets>)" \
  -g '*.props' -g '*.csproj' -g '!**/skills/**' .
```

Rules:
- Pin each analyzer to one exact version; `[2.0.295]` states the intent. A floating (`*`, `2.*`) or
  ranged version pulls new rules on the next restore and breaks a warnings-as-errors build with no
  code change. A plain `2.0.295` is a minimum, not a pin.
- Removing an analyzer package, or an `IncludeAssets` list without `analyzers` (or `ExcludeAssets`
  with it), switches its rules off: finding.
- `PrivateAssets="all"` keeps analyzers from flowing to consumers of a packed library. Note it for
  `IsPackable` libraries only.

`.editorconfig`:

```bash
# root = true at solution level; any nested .editorconfig or .globalconfig
rg -n --hidden -i "^\s*(root|is_global)\s*=" -g '.editorconfig' -g '*.globalconfig' -g '!**/skills/**' .
rg -n -i "GlobalAnalyzerConfigFiles|EditorConfigFiles" -g '*.csproj' -g '*.props' -g '*.targets' -g '!**/skills/**' .

# downgrades the diff added (diff scope)
git diff <base> -U0 -- '*.editorconfig' '*.globalconfig' | grep -E '^\+' | \
  grep -i -E 'severity\s*=\s*(none|silent|suggestion)|=\s*[a-z_]+\s*:\s*(none|silent|suggestion)\s*$|enabled_by_default\s*=\s*false|generated_code\s*=\s*true|^\+\s*\['
```

Rules:
- Every added line that lowers a rule to `none`, `silent` or `suggestion` is a finding, including
  category-wide lines (`dotnet_analyzer_diagnostic.category-<name>.severity`) and
  `roslynator_analyzers.enabled_by_default = false`. Name the rule and what it checks.
- A new section header (`[src/Core/**.cs]`) that lowers severities for one folder is the same finding.
- `generated_code = true` on hand-written code is a finding: it asks analyzers to skip those files as
  generated.
- A nested `.editorconfig` with `root = true` cuts off the solution file for its folder.
- `EnforceCodeStyleInBuild` fails the build only for IDE rules at `warning` or `error`. A style rule
  written as `true:suggestion` is a preference, not a guardrail.
- A downgrade of a rule that is quiet by default is still a finding. In SonarAnalyzer.CSharp 10.28,
  S107, S138, S1541 and S3776 report nothing until a severity is set (checked Nov 2026), so
  `S3776.severity = none` hides nothing today and records the intent to hide it tomorrow.
- Pre-existing downgrades with a comment naming the rule are the team's policy. In whole-repo scope,
  report their count in one row and list only the ones that switch off rules backing this skill
  (async, nesting, complexity, parameter count, regions).

## G3: Central Package Management

```bash
rg -n "ManagePackageVersionsCentrally" -g '*.props' -g '*.csproj' -g '!**/skills/**' .
# a version on a PackageReference (attribute or element form) and VersionOverride
rg -n -P "<PackageReference\b[^>]*\b(Version|VersionOverride)\s*=" -g '*.csproj' -g '*.props' -g '*.targets' -g '!**/skills/**' .
rg -n -U -P "<PackageReference\b[^>]*>\s*<(Version|VersionOverride)>" -g '*.csproj' -g '*.props' -g '*.targets' -g '!**/skills/**' .

# unused and duplicate central versions (single-command variant: run the two `-r '$1'` listings,
# PackageVersion names and PackageReference names, and compare them by reading)
rg -o -N -I -P '<PackageReference\s+Include="([^"]+)"' -r '$1' -g '*.csproj' -g '*.props' -g '*.targets' -g '!**/skills/**' .
for p in $(rg -o -N -I -P '<PackageVersion\s+Include="([^"]+)"' -r '$1' -g 'Directory.Packages.props' -g '!**/skills/**' .); do
  rg -q -F "Include=\"$p\"" -g '*.csproj' -g 'Directory.Build.props' -g '*.targets' -g '!**/skills/**' . || echo "unused: $p"
done
rg -o -N -I -P '<PackageVersion\s+Include="([^"]+)"' -r '$1' -g 'Directory.Packages.props' -g '!**/skills/**' . | sort | uniq -d

# license-changed packages
rg -n -i -P 'Include="(FluentAssertions|MediatR|AutoMapper|MassTransit)(\.[^"]*)?"' -g '*.props' -g '*.csproj' -g '!**/skills/**' .
```

Rules:
- CPM on: `ManagePackageVersionsCentrally` is `true` in `Directory.Packages.props`, and no project sets
  it to `false`.
- A `Version` on a `PackageReference` fails restore with NU1008 under CPM, so agents switch to
  `VersionOverride`. It compiles and bypasses the central version: every one is a finding.
- An unused `PackageVersion` is dead weight that the next agent "reuses" without anyone choosing the
  package. Finding; the fix is to delete the line.
- Duplicate `PackageVersion` items: finding.
- License-changed packages (checked Nov 2026): FluentAssertions 8.0+, MediatR 13.0+, AutoMapper 15.0+
  and MassTransit 9 ship under commercial terms; earlier versions keep their open-source license. Flag
  each new or bumped one under "Needs a decision" with the exact version. Don't call it banned.
- A new package is also a supply-chain question (does it exist, is it maintained). Hand that to
  `/security-review`; this skill only checks that it is centrally versioned.

## G4: suppressions

```bash
# project-level
rg -n -P "<(NoWarn|WarningsNotAsErrors|WarningsAsErrors)>" -g '*.csproj' -g '*.props' -g '*.targets' -g '!**/skills/**' .

# in code
rg -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "^\s*#pragma\s+warning\s+disable" .
rg -n -g '*.cs' -g '!**/Migrations/**' "SuppressMessage" . | rg -v "Justification"
rg -n -g '*.cs' -g '!**/Migrations/**' -g '!*.g.cs' -g '!*.Designer.cs' "^\s*#nullable\s+disable" .

# null-forgiving operators per file (judge clusters, not single uses)
rg -c -P -g '*.cs' -g '!**/Migrations/**' -g '!**/*Tests*/**' "(?<=[\w)\]>])!(?=[.;,)\[])" .
```

For each file with a `#pragma warning disable`, compare the disable and restore counts (single-command
variant: `rg -c` once for `disable` and once for `restore`, then compare the two lists):

```bash
rg -l -g '*.cs' -g '!**/Migrations/**' "^\s*#pragma\s+warning\s+disable" . | while read -r f; do
  echo "$f disable=$(rg -c '#pragma\s+warning\s+disable' "$f") restore=$(rg -c '#pragma\s+warning\s+restore' "$f" || echo 0)"
done
```

Rules:
- A `NoWarn` or `WarningsNotAsErrors` the diff added or extended: one finding per ID. Look each ID up
  and name what it checks (`S3168` async void, `S1066` mergeable nested ifs, `CA2016` token not
  forwarded). The IDs are a map of what the agent hid: the matching code findings belong under
  their own rule too.
- `#pragma warning disable` with no ID disables every warning to the end of the file. Finding.
- `#pragma warning disable <ID>` without a matching `restore` or without a reason comment: finding.
  A disable/restore pair around one statement with a reason is acceptable.
- `[SuppressMessage]` without `Justification = "..."`, and `[assembly: SuppressMessage]` in
  `GlobalSuppressions.cs`: finding.
- `#nullable disable` in hand-written code: finding. Generated code is out of scope.
- `!` (null-forgiving): three or more in one new file is a finding (nullable warnings silenced one by
  one). `= null!;` on EF entity navigation and required properties is the accepted EF pattern.
- `// ReSharper disable` comments affect the IDE only. Not a finding.
- In diff scope, suppressions the diff did not add are out of scope. In whole-repo scope, list
  pre-existing ones without a reason in one row with their count.

## Hardening you can suggest (don't apply unasked)

Put these under "Suggestions" in the report when the repo lacks them:
- An async-suffix naming rule in `.editorconfig`, so rule 1 no longer needs a review. The
  `dotnet_naming_rule.*.severity` line alone fails nothing in `dotnet build`; the build reports naming
  rules only through `IDE1006` (checked on SDK 10.0.401). It also flags minimal API `Handle`
  delegates: rename them `HandleAsync` or accept the churn.

  ```ini
  dotnet_diagnostic.IDE1006.severity = warning
  dotnet_naming_rule.async_methods_end_in_async.severity = error
  dotnet_naming_rule.async_methods_end_in_async.symbols = any_async_methods
  dotnet_naming_rule.async_methods_end_in_async.style = end_in_async
  dotnet_naming_symbols.any_async_methods.applicable_kinds = method
  dotnet_naming_symbols.any_async_methods.applicable_accessibilities = *
  dotnet_naming_symbols.any_async_methods.required_modifiers = async
  dotnet_naming_style.end_in_async.required_suffix = Async
  dotnet_naming_style.end_in_async.capitalization = pascal_case
  ```

- Sonar size rules at `warning` (S3776 cognitive complexity, S107 parameter count, S138 method length).
  EF migrations trip S138 at once, and `generated_code = true` does not stop SonarAnalyzer (checked
  with 10.28), so scope the exception to the migrations folder with a reason:

  ```ini
  [*.cs]
  dotnet_diagnostic.S3776.severity = warning
  dotnet_diagnostic.S107.severity = warning
  dotnet_diagnostic.S138.severity = warning

  # EF Core migrations are generated: method length is not ours to fix
  [**/Migrations/*.cs]
  dotnet_diagnostic.S138.severity = none
  ```

Turning a rule on fails the build on existing code first. Suggest it as a separate change.
