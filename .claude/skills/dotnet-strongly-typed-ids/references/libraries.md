# Libraries compared with hand-written IDs

Versions and licenses checked on nuget.org and GitHub on 2026-11-30. Neither library was compiled for
this skill; the facts below come from their README and NuGet pages.

| | Hand-written record struct | StronglyTypedId | Vogen |
|---|---|---|---|
| Package | none | `StronglyTypedId` | `Vogen` |
| Latest | n/a | 1.0.0-beta08 (2024-04-25); stable 0.2.1 (2020-05-17) | 8.0.7 (2026-07-21); 9.0.0-beta.1 prerelease |
| License | n/a | MIT | Apache-2.0 |
| How | You write ~20 lines per ID | Source generator on `[StronglyTypedId] partial struct` | Source generator on `[ValueObject<T>] partial struct` |
| Built in | What you write | `TypeConverter`, System.Text.Json converter, `IParsable<T>`, `ISpanParsable<T>` | `TypeConverter`, System.Text.Json converter |
| EF Core | Your converter | Templates from `StronglyTypedId.Templates` (e.g. `"guid-efcore"`) | `Conversions.EfCoreValueConverter`, then `HasConversion(new X.EfCoreValueConverter())` |
| Validation | Your `Create` returning a result | None (IDs only) | Static `Validate` returning `Validation.Ok` / `Validation.Invalid(...)`; `From` throws `ValueObjectValidationException` |
| Bans `new X()` / `default` | No | No | Yes: analyzer rules VOG010 (`new`) and VOG009 (`default`) |

Syntax (from the READMEs, not compiled here):

```csharp
[StronglyTypedId(Template.Guid, "guid-efcore")]
public readonly partial struct ShipmentId { }

[ValueObject<Guid>(conversions: Conversions.EfCoreValueConverter | Conversions.SystemTextJson)]
public readonly partial struct CarrierId { }
```

Pick:
- Hand-written by default. It is plain C#, every agent and reviewer can read it, and it has no beta
  dependency. This skill's examples are hand-written.
- StronglyTypedId when the team likes attributes over code and accepts that 1.0 has been in beta since
  2021 (beta04, Nov 2021; beta08, Apr 2024). Its EF converter needs the separate templates package.
- Vogen when the domain has many validated value objects and the team wants `new`/`default` blocked at
  compile time. Its `From` throws on invalid input; wrap it in a factory that returns the repo's result
  type if the repo forbids exceptions for validation.
- Never mix styles in one repo. If a library is already used, follow it.
