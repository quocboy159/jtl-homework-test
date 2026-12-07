# Large repositories: sample, don't read everything

Measure first, then pick a mode:

```bash
find . -name "*.csproj" -not -path "*/bin/*" -not -path "*/obj/*" | wc -l
find . -name "*.cs" -not -path "*/bin/*" -not -path "*/obj/*" -not -name "*.Designer.cs" | wc -l
find . -name "*.sln" -o -name "*.slnx" -o -name "*.slnf" | grep -v "/bin/"
```

| Size | Mode |
|---|---|
| Up to 30 projects, 1,500 `.cs` files | Full: every project file, every `Program.cs`, every DbContext, two features per module |
| 30 to 150 projects | Sampled: all project files and hosts; per module one write feature and one read feature |
| Over 150 projects or several solutions | Scoped: ask which solution or area the reader owns; map the rest at module level only |

## What to always read (cheap, high value)

- Every `*.csproj` (references, TFM, packages): grep them, don't open them one by one.
- `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `.editorconfig` header only.
- Every host: each file with `WebApplication.CreateBuilder` or `Host.CreateApplicationBuilder`.
- Every `*DbContext.cs` class declaration and its registration.
- `docker-compose*.yml`, `*.AppHost` `Program.cs`, `appsettings.json` keys.

## What to sample

- Features: per module, the endpoint with the most dependencies (constructor parameters, injected
  services) plus one simple read. List the rest by folder name only.
- Migrations: the newest one per DbContext and the `*ModelSnapshot.cs` (it holds the whole model).
  Never read old migrations.
- Tests: count `[Fact]`/`[Test]` per project with `grep -c`; open one base class or fixture.

## What to skip

- `bin/`, `obj/`, `node_modules/`, `wwwroot/lib/`, generated files (`*.Designer.cs`, `*.g.cs`,
  `Migrations/*` except the newest and the snapshot), vendored code, frontend apps beyond their entry point.

## Say what you sampled

Put one line under the header: "Sampled: 2 features per module (list), newest migration per context;
`Legacy/*` (40 projects) mapped by references only." A reader then knows which claims cover everything
and which cover a sample.

## Several solutions or `.slnf` filters

- List them all. Pick the one the CI builds (look in `.github/workflows/*.yml`, `azure-pipelines.yml`,
  `Dockerfile` `dotnet build`/`publish` lines). State which one the doc describes.
- A `.slnf` is a filter over a `.sln` (JSON with a `projects` array). `dotnet sln Team.slnf list` lists
  only the filtered projects (SDK 10.0.401); map the full solution, then say which filter a team uses.
