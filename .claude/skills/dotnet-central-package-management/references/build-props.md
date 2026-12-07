# Directory.Build.props: properties, nesting, tests, warnings

Defaults below were read with `dotnet msbuild <project> -getProperty:<Name>` on SDK 10.0.401 for a plain
`dotnet new classlib` (net10.0) on 2026-11-30. Docs: https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props
and https://learn.microsoft.com/en-us/visualstudio/msbuild/customize-by-directory.

## Properties

| Property | net10.0 default | Recommended in Directory.Build.props | Notes |
|---|---|---|---|
| `TargetFramework` | (none) | `net10.0` when all projects share it | Multi-target projects clear it: `<TargetFramework></TargetFramework>` |
| `Nullable` | not set (templates add `enable`) | `enable` | |
| `ImplicitUsings` | not set (templates add `enable`) | `enable` | |
| `LangVersion` | 14.0 | don't set | Only for a preview feature, with a comment |
| `TreatWarningsAsErrors` | false | true | Also turns NuGet warnings (NU1510, NU1901-1904) into errors |
| `AnalysisLevel` | `latest` (= 10.0 on SDK 10) | `10.0` | `latest` became 11.0 on SDK 11 with a net10.0 project (measured) |
| `AnalysisMode` | empty (= Default) | `Recommended`, later `All` | Or compound `AnalysisLevel` `10.0-recommended` |
| `EnforceCodeStyleInBuild` | false | true | Runs IDE rules that `.editorconfig` sets to warning or error |
| `GenerateDocumentationFile` | false | true | Needed for IDE0005 on build; add `CS1591` to `NoWarn` unless you document every public API |
| `CodeAnalysisTreatWarningsAsErrors` | follows `-warnaserror` | don't set | Setting it to false keeps CA warnings as warnings under TWAE (measured) |
| `EnableNETAnalyzers` | true | don't set | Built-in CA analyzers, on for net5.0+ |
| `NuGetAudit` / `NuGetAuditMode` / `NuGetAuditLevel` | true / all / low | true / all / moderate | net9.0 projects default to `direct` (measured) |
| `RestoreEnablePackagePruning` | true (net10.0), false (net9.0) | don't set | Source of NU1510 |
| `IsPackable` | true | false in tests and hosts that never ship as packages | |

Per-category overrides exist: `AnalysisModeSecurity`, `AnalysisLevelPerformance`, and so on (Design, Documentation,
Globalization, Interoperability, Maintainability, Naming, Performance, SingleFile, Reliability, Security, Style, Usage).

## Where properties are visible

`Directory.Build.props` is imported early (from `Microsoft.Common.props`), before the csproj body and before
package and SDK targets.

| Expression | In Directory.Build.props | In Directory.Build.targets |
|---|---|---|
| `$(MSBuildProjectName)`, `$(MSBuildProjectDirectory)` | yes | yes |
| `$(TargetFramework)` set in the csproj | empty (measured) | yes |
| `$(IsTestProject)` (set by Microsoft.NET.Test.Sdk) | empty (measured) | yes |
| xunit.v3 on Microsoft.Testing.Platform without Microsoft.NET.Test.Sdk | `IsTestProject` empty everywhere (measured) | |

Properties set in a csproj override `Directory.Build.props`. To force a value no project can change, set it in
`Directory.Build.targets` (imported late). Debug placement with `dotnet msbuild -pp:out.xml <project>`.

## Nesting

```xml
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))"
          Condition="'' != $([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
  <!-- folder-specific settings after the import, so they win -->
</Project>
```

- MSBuild stops at the first `Directory.Build.props` above the project. Without the import the folder loses
  `TargetFramework` and the rest (NETSDK1013, measured).
- The import goes first; settings after it override the parent.
- Wrapping the property function in quotes in the `Condition` fails with MSB4092 (measured). Copy the line above.
- `ImportDirectoryBuildProps=false` (set before the import point, e.g. as a global property) disables the file.

## Test projects

`examples/tests/Directory.Build.props`:
- imports the root file;
- `IsPackable=false`, `OutputType=Exe` (xunit.v3 and Microsoft.Testing.Platform run tests as executables);
- `NoWarn` for rules test code breaks by design: CA1707 (underscores in sentence-style test names) fires under
  `AnalysisMode All` (measured). Under `Recommended` it doesn't. Add others only after you see them;
- shared test packages without versions (`<PackageReference Include="xunit.v3" />`) and `<Using Include="Xunit" />`.

Keep `GenerateDocumentationFile` on in tests: with it off and IDE0005 enforced, the build fails with
`error EnableGenerateDocumentationFile` (measured). Keep nullable and warnings as errors on.

No `tests/` folder? Use a name condition in the root file:

```xml
<PropertyGroup Condition="$(MSBuildProjectName.EndsWith('.Tests'))">
  <IsPackable>false</IsPackable>
</PropertyGroup>
```

## Turning on warnings as errors in an existing repo

1. Before switching it on, count the warnings by id (MSBuild prints each one twice, hence `sort -u`):
   ```bash
   dotnet build --no-incremental 2>&1 | grep -E ': (warning|error) ' | sed 's/ \[[^]]*\]$//' | sort -u |
     grep -oE '(warning|error) [A-Z]+[0-9]+' | sort | uniq -c | sort -rn
   ```
2. Fix the ids with few hits and real bugs first (nullable warnings, CA2016 cancellation token, CA1849 sync over async).
3. Policy decisions go in `.editorconfig`:
   ```ini
   [*.cs]
   # ASP.NET Core has no SynchronizationContext
   dotnet_diagnostic.MA0004.severity = none
   dotnet_diagnostic.CA2007.severity = none
   ```
4. What is left is debt: one tracked list, with an issue link, in `Directory.Build.props`:
   ```xml
   <PropertyGroup Label="Warnings baseline (issue #123, remove ids as they reach zero)">
     <WarningsNotAsErrors>$(WarningsNotAsErrors);CA1062;CA1848</WarningsNotAsErrors>
   </PropertyGroup>
   ```
   `WarningsNotAsErrors` keeps them in the build output (measured with MA0004); `NoWarn` hides them. Prefer the first.
5. Never add `#pragma warning disable` across many files to get green, and never `NoWarn` NU1510 or NU190x.

## .editorconfig pointer

One `.editorconfig` at the repo root with `root = true`: formatting, naming and `dotnet_diagnostic.<id>.severity`.
Code style rules (IDExxxx) run on build only when `EnforceCodeStyleInBuild` is true and their severity is warning
or error there. Analyzer severities belong in `.editorconfig`, not in `NoWarn`, so IDEs and CI agree.
`examples/.editorconfig` is the minimal file used by the validated solution. Rule choices: dotnet-clean-code-review.
