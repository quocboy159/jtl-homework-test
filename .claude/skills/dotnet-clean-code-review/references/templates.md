# The three starter templates

What this review needs to know when the repo was created from one of the starter templates
(vertical-slices, modular-monolith, microservices). Recognize them by layout, not by name.

| Template | Solution | Feature folder |
|---|---|---|
| vertical-slices | `src/NetProjectTemplate.slnx` | `src/Core/<Module>/Features/<UseCase>/<UseCase>.Endpoint.cs`, `.Handler.cs`, `.Validator.cs`, `.Mapping.cs` |
| modular-monolith | `src/ModularMonolithTemplate.sln` | `src/<Module>/Modules.<Module>.Features/Features/<UseCase>/...` |
| microservices | `src/Microservices.slnx` | `src/<Module>/<Name>Service.Features/Features/<UseCase>/...` (e.g. `src/Shipments/ShipmentService.Features`) |

All three keep `Directory.Build.props`, `Directory.Packages.props` and `.editorconfig` in `src/`, next to
the solution, not at the repo root.

## Build settings per template

| | vertical-slices | modular-monolith | microservices |
|---|---|---|---|
| `Nullable`, `AnalysisLevel latest`, `AnalysisMode All` | yes | yes | yes |
| `TreatWarningsAsErrors`, `CodeAnalysisTreatWarningsAsErrors`, `EnforceCodeStyleInBuild` | yes | yes | not set: warnings stay warnings |
| Analyzers in `Directory.Build.props` | Meziantou, Sonar, Roslynator, xunit.analyzers | same | Meziantou, Sonar |
| Analyzer versions | pinned `[x.y.z]` | pinned `[x.y.z]` | plain versions (minimums) |
| CPM | on | on | on |

Build commands (run from the repo root):

```bash
dotnet build src/NetProjectTemplate.slnx -nologo        # vertical-slices
dotnet build src/ModularMonolithTemplate.sln -nologo    # modular-monolith
dotnet build src/Microservices.slnx -nologo             # microservices: count warnings, they don't fail the build
dotnet test src/Tests/Tests.Unit -nologo                # vertical-slices unit tests (no Docker)
```

Integration test projects use Testcontainers and need Docker.

In a microservices repo, fix mode cannot rely on a red build: record the warning count with
`--no-incremental` before and after, and the count must not grow. In a whole-repo review, the missing
G1 settings and the unpinned analyzers are G1/G2 findings marked pre-existing.

## Deliberate patterns: not findings

| Pattern | Where | Why it stays |
|---|---|---|
| `internal interface I<UseCase>Handler : IHandler` with one `sealed` implementation | every feature | Reflection registration finds handlers through the `IHandler` marker. Not rule 6 |
| `public class <UseCase>Endpoint : IApiEndpoint` with `private static async Task<IResult> Handle(...)` | every feature | Minimal API route delegate. Not rule 1 (suffix) |
| `RouteConsts`, `<Module>Errors`, `Result<T>`, `Error`, `ToProblem()` | `Features/Shared` | The house error and route conventions |
| `I<Module>ModuleApi` with `<Module>ModuleApi` and `Traced<Module>ModuleApi` | vertical-slices `InternalApi`, modular-monolith `PublicApi` | Two implementations (decorator) and a cross-module contract. Not rule 6 |
| `I<Service>ServiceApi` with no implementation | microservices `External/` | Refit generates the client. Not rule 6 |
| `IClientAuthorizationService` in Domain, implemented in Infrastructure | all three | Dependency inversion across projects. Not rule 6 |
| `= null!;` on entity properties, private parameterless constructors | `Domain/**/Entities` | EF Core materialization. Not G4 |
| `// ReSharper disable once CheckNamespace` in `DependencyInjection.cs` | composition roots | IDE hint so extension methods live in `Microsoft.Extensions.DependencyInjection`. Not G4 |
| `MassTransit` 8.x | microservices | v8 keeps its open-source license; moving to v9 is a license decision (G3) |

## Pre-existing items in the baseline

In diff scope, ignore everything below unless the diff touches it. In whole-repo scope, report each
group once, marked pre-existing, instead of one row per line.

- G4: `<NoWarn>$(NoWarn);ASPIRE010</NoWarn>` in the AppHost project of all three (an Aspire diagnostic the templates suppress on purpose).
- G4: `[SuppressMessage]` without `Justification` on seeding code (`S2245` random test data, `MA0051`
  long seed methods), `S3241` in ServiceDefaults `Extensions.cs`, `IDE0032` in `Result.cs`, three in
  the Result unit tests.
- G4: `#pragma warning disable S6781` / `restore` around the JWT signing key line in the Common
  Infrastructure `DependencyInjection.cs` (all three), and a `CA5404` pair in
  `ClientAuthorizationService.cs` (vertical-slices, modular-monolith). Paired and scoped to one
  statement; they only lack a reason comment.
- G4: `#pragma warning disable 612, 618` in EF migrations: generated code, out of scope.
- G2: about 80 rules lowered to `none` or `suggestion` in `.editorconfig`, each under a comment naming
  the rule. Team policy; only new lines count.
- G2: a `[**/Migrations/*.cs]` section at the end of `.editorconfig` (all three): `generated_code = true`
  and IDE0161, MA0051, S4581, CA1861, S1186 set to `none`, so a scaffolded migration builds unedited.
  Scoped to EF-generated files, so not the "`generated_code` on hand-written code" finding; it only lacks
  a reason comment. Older copies of the templates don't have it.
- G3: unused `PackageVersion` lines. vertical-slices and modular-monolith:
  `Microsoft.Extensions.DependencyInjection.Abstractions`. microservices: six, including
  `Roslynator.Analyzers` and `xunit.analyzers` (versions but no reference, so those analyzers don't run).

Templates change over time. Re-run the G sweeps instead of trusting this list blindly; it tells you
what "normal" looks like, not what to skip.
