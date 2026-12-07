# AGENTS.md skeleton with a line budget

Total: under 100 lines, including headings and blank lines. Fill each section from what you saw in the
code and ran in the terminal. Delete a section rather than fill it with general advice.

```markdown
# AGENTS.md

<Name>: <what it does, for whom, 1 line>. <Architecture in plain words, 1 line>.

## Stack                                                   (2-4 lines)
- .NET <TFM from csproj> (SDK pinned in global.json: <version> | not pinned), C# <LangVersion if set>
- ASP.NET Core Minimal APIs | controllers, EF Core <version> + <provider>, <validation library>
- <Result/error library or "own Result<T> in <project>">, <auth>, <messaging, if any>
- Tests: <xUnit|NUnit|MSTest>, <NSubstitute|Moq>, <Shouldly|Assert|FluentAssertions>, <Testcontainers + Respawn>

## Project map                                             (8-15 lines)
- `<path>`: <what lives there>. New <endpoint|handler|validator> goes in `<path>/Features/<UseCase>/`.
- `<path>`: entities, value objects, policy constants. New entity: `<path>/<Module>/Entities/`.
- `<path>`: DbContexts, EF configurations (`Database/Mapping/`), migrations (`Database/Migrations/`).
- `<path>`: cross-module contracts. Other modules call only these.
- `<path>`: host, DI composition, seeding. `<path>`: Aspire AppHost.
- Tests: `<unit project>` (<what>), `<integration project>` (<what>), `<architecture tests>`.

## Commands (run from the repo root)                      (5-10 lines)
- Build: `dotnet build <solution> -warnaserror`
- All tests (needs Docker running, ~<n> min): `dotnet test <solution>`
- Unit tests only, no Docker: `dotnet test <unit test project>`
- Run (needs Docker): `dotnet run --project <AppHost or Host>`
- Migration (<Module>): `dotnet ef migrations add <Name> --project <infra> --startup-project <host> --context <X>DbContext --output-dir <dir>`

## Conventions                                             (10-20 lines)
- New feature: copy `<path to a complete feature folder>` (<files in it>).
- Endpoint: <class implements X, registered by Y>; route constants in `<RouteConsts path>`.
- Handler: <shape: interface + sealed class, registered by scan>; returns `<Result type>`, never throws for business errors.
- Errors: `<Module>Errors` in `<path>`; codes `"<Module>.<Name>"`; endpoint maps them with `<ToProblem or similar>`.
- Validation: <where it runs>; validators are `<visibility>` because <DI scan>.
- Auth: `.RequireAuthorization(<PolicyConsts>.<Name>)`; policy names `"<resource>:<action>"` in `<path>`.
- Data: `<DbContext>` injected into handlers; <projection/AsNoTracking rule if the code follows it>.
- Mapping: <extension methods in <UseCase>.Mapping.cs | other>.
- Cross-module: <only through PublicApi interfaces | events>.

## Do not                                                  (3-8 lines)
- <Pattern> (not in Directory.Packages.props): <what to do instead>.
- Reference another module's Domain, Features or Infrastructure project.

## Testing                                                 (3-6 lines)
- Test names: `<observed pattern, e.g. Method_ShouldResult_WhenCondition>`.
- New endpoint: integration tests in `<path>` (happy path, main error, 401/403); handler/entity rules in `<unit path>`.
- <Fixture facts: shared collection, Respawn reset, test host environment, seeded users>.

## Gotchas                                                 (0-10 lines, grows)
- <Fact an agent got wrong, stated as the rule.>

## More                                                    (2-3 lines)
- Repeated tasks: skills in `<skills folder>`.
- Security review: run `/security-review` (Claude Code) on auth, permission and data-access changes.
```

## Good and bad lines

| Bad (not checkable or wrong place) | Good (checkable) |
|---|---|
| Follow Clean Architecture. | Domain has no reference to Infrastructure (enforced by `Tests.Architecture`). |
| Use vertical slices. | New feature: copy `src/Core/Shipments/Features/CreateShipment/`. |
| Write unit tests. | New endpoint: tests in `src/Tests/Tests.Integration/Tests/<UseCase>/` for 200, the main error, 401 and 403. |
| Use proper error handling. | Handlers return `Result<T>`; endpoints return `response.Errors.ToProblem()`. |
| Use tabs, 4 spaces wide. | (nothing: `.editorconfig` enforces it) |
| Run the migrations. | `dotnet ef migrations add <Name> --project src/Infrastructure --startup-project src/WebApi.Host --context ShipmentsDbContext --output-dir Shipments/Database/Migrations` |
| We moved from MediatR in 2024. | (nothing: history) |
| Connection string: `Server=...` | (nothing: secret and host) |
| Handlers have no interfaces. (from memory) | Handler: `internal interface I<UseCase>Handler : IHandler` + `internal sealed class`, registered by assembly scan. |

## Writing rules

- One fact per bullet, under 120 characters where possible. Put paths and type names in backticks.
- Use the repo's own words: its project names, folder names, type names, test name pattern.
- Commands go in inline code or a fenced block exactly as you ran them, from the repo root.
- No placeholders left in the final file except `<Name>` in the migration command.
- Prefer a pointer to a file over a code sample. One 3-line sample is the maximum, and only for a
  shape agents keep getting wrong.
- Don't use `@` before file paths in AGENTS.md unless you want them imported into every Claude session
  (and other agents ignore `@`). Write paths in backticks.
