# The free modular monolith template

Checked on the free template on .NET 10 on 2026-11-30. If the repo was generated from it and changed since, or
already has `Directory.*.props` files, trust the repo.

## Layout

```
ModularMonolith.slnx                        solution at the repo root
global.json                                 SDK 10.0.100, rollForward latestFeature
ModularMonolith.Host/                       Web SDK host (Carter, Serilog, OpenAPI + Swagger UI, EF Core Design)
Carriers/  Modules.Carriers.{Domain,Infrastructure,Features,PublicApi}
Shipments/ Modules.Shipments.{Domain,Infrastructure,Features}
Stocks/    Modules.Stocks.{Domain,Infrastructure,Features,PublicApi}
Common/    Modules.Common.Features
docker-compose.yml, .dockerignore           Postgres only, no Dockerfile
```

- 13 projects, each with its own `TargetFramework`, `Nullable` and `ImplicitUsings`.
- No `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig` or test projects.
- 24 versioned `PackageReference` items, 13 packages, no conflicts (`examples/list-package-versions.sh`).
- `Features` projects use `FrameworkReference Microsoft.AspNetCore.App`. Infrastructure projects use EF Core +
  Npgsql + EFCore.NamingConventions (snake_case).

## Recipe (validated on a copy of the template with SDK 10.0.401)

1. Run the inventory: a repo generated from the template may have mixed versions since.
2. Add `Directory.Packages.props` next to the `.slnx` with one `PackageVersion` for each of the 13 packages, grouped
   (Web: Carter, ErrorOr, FluentValidation.DependencyInjectionExtensions, Microsoft.AspNetCore.OpenApi,
   Swashbuckle.AspNetCore.SwaggerUI;
   Database: EFCore.NamingConventions, Microsoft.EntityFrameworkCore, ...Design, Npgsql.EntityFrameworkCore.PostgreSQL;
   other: Bogus, Serilog.AspNetCore, Serilog.Sinks.Console).
3. Strip versions with the perl recipe in `migration.md`. `Microsoft.EntityFrameworkCore.Design` in the host keeps its
   `PrivateAssets`/`IncludeAssets` child elements.
4. Add `Directory.Build.props` with `TargetFramework`, `Nullable`, `ImplicitUsings`; remove them from all 13 csproj
   files. The host keeps `DockerDefaultTargetOS`.
5. Result: restore clean, build unchanged, and `dotnet package list --include-transitive --format json`
   identical before and after (measured on a copy of the template).
6. Code quality commit (`AnalysisLevel` = the TFM version, `AnalysisMode Recommended`, `EnforceCodeStyleInBuild`,
   `GenerateDocumentationFile` + CS1591, Meziantou.Analyzer as `GlobalPackageReference`) surfaced 127 warnings on the
   template's .NET 9 source before `TreatWarningsAsErrors` (the .NET 10 template fixed the CS8620):

   | Id | Count | Usual decision |
   |---|---|---|
   | MA0004 | 38 | `.editorconfig` severity none: ASP.NET Core has no SynchronizationContext |
   | CA1848 | 38 | Fix with `[LoggerMessage]` over time; baseline in `WarningsNotAsErrors` with an issue |
   | MA0048 | 18 | File name must match type name: fix or set severity none if the repo keeps several types per file on purpose |
   | MA0016 | 13 | Prefer collection abstractions in public signatures: fix or baseline |
   | MA0002, CA1716, CA1711, CA2254, CA2208, CA2201, CA1860, MA0051, MA0015 | 1 to 4 each | Fix |

   Turn on `TreatWarningsAsErrors` only after the list is fixed or baselined.
7. Tests don't exist yet, so there is no `tests/Directory.Build.props` to write. When tests are added, create it from
   `examples/tests/Directory.Build.props` (for writing the tests themselves: dotnet-write-integration-tests).

## Build commands

```bash
dotnet restore ModularMonolith.slnx
dotnet build ModularMonolith.slnx -warnaserror
```

Don't upgrade the target framework or package versions in the same PR as the CPM move.
