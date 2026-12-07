# NuGet audit and keeping versions current

Docs: https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages and
https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-package-update (checked 2026-11-30).
"Measured" = SDK 10.0.401 on the scratch solution behind `examples/`.

## Audit settings

| Property | Default | Values |
|---|---|---|
| `NuGetAudit` | true | true, false |
| `NuGetAuditMode` | `all` for net10.0+, `direct` otherwise (SDK 10.0.100 / NuGet 7.0) | direct, all |
| `NuGetAuditLevel` | low | low, moderate, high, critical |

- Audit runs during every restore against the audit sources (nuget.org by default, data from the GitHub Advisory
  Database). Codes: NU1900 (source error), NU1901-NU1904 (low to critical), NU1905 (source has no data).
- Multi-targeted projects: if any framework selects `all`, all frameworks use it.
- Private feed only? Add an audit source in `nuget.config` so audit still has data:
  ```xml
  <auditSources>
    <clear />
    <add key="nuget.org" value="https://data.nuget.org/v3/index.json" />
  </auditSources>
  ```
- Package pruning (.NET 10) removes framework-provided packages from the graph, which removes false positives
  from `all` mode.

## Warnings as errors and audit

With `TreatWarningsAsErrors` true, a new advisory published tonight fails tomorrow's build of an unrelated PR
(measured: NU1903 became a restore error). Keep audit warnings non-fatal locally and fail one CI step:

```xml
<PropertyGroup Label="NuGet audit">
  <NuGetAuditCodes>NU1900;NU1901;NU1902;NU1903;NU1904;NU1905</NuGetAuditCodes>
  <WarningsAsErrors Condition="'$(AuditPipeline)' == 'true'">$(WarningsAsErrors);$(NuGetAuditCodes)</WarningsAsErrors>
  <WarningsNotAsErrors Condition="'$(AuditPipeline)' != 'true'">$(WarningsNotAsErrors);$(NuGetAuditCodes)</WarningsNotAsErrors>
</PropertyGroup>
```

```bash
dotnet restore -p:AuditPipeline=true    # CI audit step: exit 1 on a finding (measured)
```

- `AuditPipeline` is just a property name; an environment variable with the same name works too.
- `dotnet package list --vulnerable --include-transitive` prints findings but exits 0 (measured). Don't use its
  exit code as the gate.
- Optional: a `Directory.Solution.targets` check that `RestoreProjectsAuditedCount` equals `RestoreProjectCount`
  (see the audit docs) proves every project was audited.

## Fixing a finding

1. Direct package: raise its `PackageVersion`. `dotnet package update --vulnerable` does it for you and edits
   `Directory.Packages.props`: it picks the lowest version without known advisories (measured: Newtonsoft.Json
   12.0.1 to 13.0.1).
2. Transitive package: `dotnet nuget why <package>` shows the path. Update the closest direct package first. If none
   has a fix, add a `PackageVersion` and turn on transitive pinning (apps), or a direct reference (libraries), and
   remove it when the direct package catches up.
3. No fix exists and the advisory doesn't apply: suppress that advisory only, with a reason:
   ```xml
   <ItemGroup>
     <!-- Only reachable through XYZ, which we don't call. Review 2027-03. -->
     <NuGetAuditSuppress Include="https://github.com/advisories/GHSA-xxxx-xxxx-xxxx" />
   </ItemGroup>
   ```
   Never `NoWarn` NU1901-NU1904: that hides every future advisory too.

`dotnet package update --vulnerable` fails when the audit codes are errors ("Restore failed", then "Unhandled
exception: Specified method is not supported", nothing changed; measured). Run it without `-p:AuditPipeline=true`.

## Outdated checks and updates (.NET 10 SDK)

```bash
dotnet package list --outdated --highest-patch      # safe patch bumps
dotnet package list --outdated --highest-minor
dotnet package update Microsoft.EntityFrameworkCore Microsoft.EntityFrameworkCore.Design@10.0.15
```

- `dotnet package update` and `dotnet package list` are the .NET 10 names (`dotnet list package` still works);
  both read and write `Directory.Packages.props` under CPM (measured).
- `dotnet package update` without package names tries the newest version of everything. On a net10.0 repo it picked
  11.0.0 packages that only support net11.0, failed with NU1202 and changed nothing (measured). Name the packages.
- `dotnet package add X` under CPM adds a `PackageVersion` and a version-less reference (measured). With
  `--version`, it overwrites an existing central version, including downgrades (measured).
- One package family per PR (EF Core and its provider together), build and test, then merge.

## Dependabot and Renovate

| Tool | CPM support | Notes |
|---|---|---|
| Dependabot (`package-ecosystem: nuget`) | Yes: the NuGet updater rewritten in 2025 detects `Directory.Packages.props` and respects `global.json` (https://devblogs.microsoft.com/dotnet/the-new-dependabot-nuget-updater/, 2025-08-04) | GitHub's ecosystem table does not mention CPM; a reported gap: files moved with `DirectoryPackagesPropsPath` |
| Renovate (`nuget` manager) | Yes: default file patterns include `*.props` and `*.targets`; it extracts `PackageVersion`, `GlobalPackageReference` and `VersionOverride` (https://docs.renovatebot.com/modules/manager/nuget/, source `lib/modules/manager/nuget/extract.ts`) | Also updates the SDK in `global.json` (`dotnet-sdk`) |

Group related packages (EF Core, OpenTelemetry, xunit) into one update so the central file never holds half a family.
