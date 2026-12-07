# CPM features and their trade-offs

Source: https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management (checked 2026-11-30).
"Measured" = observed with SDK 10.0.401 on the scratch solution behind `examples/`.

## Turning it on and off

- `ManagePackageVersionsCentrally=true` in `Directory.Packages.props` (the `dotnet new packagesprops` template does it).
  Setting it in `Directory.Build.props` as well is redundant; keep one place.
- One project can opt out with `<ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>` in its csproj.
  It then needs `Version` on every reference and loses every `GlobalPackageReference` (measured). Use it for a
  project you can't migrate yet, with a comment and an issue.

## VersionOverride

```xml
<!-- Pinned until https://github.com/org/repo/issues/123 is fixed; remove when FluentValidation 12.3 ships -->
<PackageReference Include="FluentValidation" VersionOverride="12.1.0" />
```

- Takes precedence over the central version for that project only (measured).
- `Version` on the reference is NU1008, not an override.
- `CentralPackageVersionOverrideEnabled=false` turns every `VersionOverride` into NU1013 (measured). Use it in
  repos that want zero exceptions.
- Each override is a second version of the same package in one solution: the problem CPM exists to remove. Keep a
  reason and an exit condition next to it, and review them when bumping the package.

## Transitive pinning

```xml
<CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
```

| | Off (default) | On |
|---|---|---|
| `PackageVersion` for a package only used transitively | Ignored silently (measured) | Pins it for every project that pulls it in |
| Transitive version picked | Lowest that satisfies the ranges (a library with only EFCore.NamingConventions got EF Core 10.0.1, measured) | The central version |
| Central version lower than a dependency needs | Not applicable | NU1109 error (measured) |
| `dotnet pack` of a library | Only direct references become dependencies | Pinned transitive packages also become direct dependencies in the nuspec (measured: EF Core, Relational, Logging.Abstractions) |

When to turn it on:
- An application (not a published library) must lift a vulnerable transitive package and the direct package has no
  fixed release yet. Pinning beats adding fake direct references in many csproj files.
- A large app repo wants every transitive version visible in one file.

When to keep it off:
- The repo publishes NuGet packages: pinned versions leak into your consumers' dependency graph.
- You can fix the vulnerability by updating the direct package (preferred by the NuGet docs).

Remove a pin once the direct package catches up. Until then it fixes the version: a later update of the direct
package that needs more fails with NU1109 until you raise the pin.

## GlobalPackageReference

```xml
<ItemGroup>
  <GlobalPackageReference Include="Meziantou.Analyzer" Version="3.0.343" />
</ItemGroup>
```

- Goes in `Directory.Packages.props`. Every project with CPM on gets it with `IncludeAssets` runtime, build,
  native, contentFiles, analyzers and `PrivateAssets` all. Available since SDK 7.0.100 / NuGet 6.4.
- Use it for analyzers and build-only packages (the docs' example is Nerdbank.GitVersioning).
- Not for test packages or anything with compile assets: it reaches every project and adds no compile reference.
- A project `PackageReference` with the same id is NU1504 (measured): remove the project one.
- The common alternative, `PackageReference` with `IncludeAssets` only in `Directory.Build.props`, leaks the analyzer
  into the nuspec of every packed project (measured). If you keep that form, add `PrivateAssets="all"`.

## Nested Directory.Packages.props

Only the nearest file is imported. A sub-folder file must import the parent itself:

```xml
<Project>
  <Import Project="$([MSBuild]::GetPathOfFileAbove(Directory.Packages.props, $(MSBuildThisFileDirectory)..))" />
  <ItemGroup>
    <PackageVersion Update="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.14" />
  </ItemGroup>
</Project>
```

- Without the import the root file is ignored for that folder, CPM is off there and restore fails with NU1015
  (measured).
- `Update` changes an existing central entry; `Include` of an id the parent already has is a duplicate (NU1506).
- Prefer one file. Nested files are for a sub-tree that really must differ (a samples folder, a legacy area).

## Versions per target framework

```xml
<PackageVersion Include="PackageA" Version="1.0.0" Condition="'$(TargetFramework)' == 'netstandard2.0'" />
<PackageVersion Include="PackageA" Version="2.0.0" Condition="'$(TargetFramework)' == 'net10.0'" />
```

Works in `Directory.Packages.props` because restore evaluates it per target framework. Use it for multi-targeted
libraries only.

## Restore codes you will meet

| Code | Meaning | Fix |
|---|---|---|
| NU1008 | `Version` on a `PackageReference` under CPM | Move it to `PackageVersion` (or `VersionOverride`) |
| NU1009 | `PackageVersion` for an SDK implicit package | Delete the `PackageVersion` |
| NU1010 | `PackageReference` without a `PackageVersion` | Add the `PackageVersion` |
| NU1013 | `VersionOverride` while overrides are disabled | Remove it or allow overrides |
| NU1015 | Reference without any version (CPM off, props file missing) | Check the import chain, Docker copies |
| NU1109 | Pinned version lower than a dependency needs | Raise the central version |
| NU1504 / NU1506 | Duplicate `PackageReference` / `PackageVersion` | Remove one (restore used the first `PackageVersion`, measured) |
| NU1507 | Two or more HTTP sources without package source mapping | Add `packageSourceMapping` to `nuget.config` |
| NU1510 | Direct reference to a package the framework already has (.NET 10) | Delete the reference |
| NU1605 | Package downgrade | Raise the lower version |
