# Choosing the replacement, and the license facts

Facts checked on nuget.org, GitHub and the vendor sites on 2026-11-30. Re-check versions before you quote
them to a user: they change.

## AutoMapper license and security

- 2025-04-02: Jimmy Bogard announced that AutoMapper and MediatR would go commercial.
- 2025-07-02: commercial editions launched under Lucky Penny Software. AutoMapper 15.0.0 is the first
  version under the dual license: Reciprocal Public License 1.5 (RPL-1.5) or the Lucky Penny commercial
  license. RPL-1.5 is a reciprocal license: if you don't want to publish the source of what you build with
  it, you need the commercial license.
- Versions before 15.0.0 keep their original license. 14.0.0 (2025-02-14) is MIT and is the last free
  version for closed-source commercial use.
- The commercial license has a free Community tier for organizations under 5,000,000 USD annual gross
  revenue that never raised more than 10,000,000 USD outside capital; government agencies don't qualify.
  Paid tiers are priced by team size. Keys last 12 months.
- Without a license key AutoMapper logs a warning; mapping still works. The key goes in `cfg.LicenseKey`
  or the `AUTOMAPPER_LICENSE_KEY` environment variable (16.2.0 and later).
- Latest stable on 2026-11-30: 17.0.0 (2026-11-12).

Security (all high, CVSS 7.5, denial of service through uncontrolled recursion when mapping deeply nested
input):

| Advisory | Affected | Fixed in |
|---|---|---|
| GHSA-rvv3-g6hj-g44x (CVE-2026-32933), 2026-03-13 | < 15.1.1, 16.0.0 to < 16.1.1 | 15.1.1, 16.1.1 |
| GHSA-gpwp-5797-mjff (CVE-2026-128081), 2026-11-05 | < 15.1.4, 16.0.0 to < 16.3.0 | 15.1.4, 16.3.0 |
| GHSA-6vhm-j9h7-f9gh (CVE-2026-128082), 2026-11-05 | < 15.1.4, 16.0.0 to < 16.3.0 | 15.1.4, 16.3.0 |

No fix exists for 14.x or earlier. `dotnet restore` on AutoMapper 14.0.0 prints NU1903 for all three
(measured). "Stay on the last free version" therefore means accepting three open advisories, or making sure
no untrusted input reaches a mapping with recursive types.

## Alternatives

- **Riok.Mapperly**: source generator, Apache-2.0, 4.3.1 stable (2025-12-22), 5.0.0 in prerelease
  (`5.0.0-next.14` on 2026-11-18). Targets netstandard2.0, no runtime dependency. Generates `IQueryable`
  projections. `references/mapperly.md`.
- **Mapster**: MIT, 10.0.14 stable (2026-11-02). Runtime mapping with `Adapt<T>()` and
  `ProjectToType<T>()`, plus optional code generation with Mapster.Tool.

## Comparison

| | Manual extension methods | Mapperly | Mapster | Stay on AutoMapper 14.0.0 |
|---|---|---|---|---|
| License | Your code | Apache-2.0 | MIT | MIT (frozen) |
| Missing member found | Compile error with positional records or `required` | Build diagnostic (RMG012 warning by default; make it an error) | Runtime, or a config validation test | Runtime, or `AssertConfigurationIsValid` test |
| Runtime reflection | None | None (generated code) | Runtime-compiled expressions unless Mapster.Tool is used | Runtime-compiled expressions |
| EF Core projection | Hand-written `Expression` | Generated `IQueryable<T>` method | `ProjectToType<T>()` | `ProjectTo<T>()` |
| Debugging | Step into the method | Step into the generated `.g.cs` | Into the library | Into the library |
| Custom logic | Plain C# | Attributes plus user methods | Fluent config | Fluent config |
| Security fixes | Yours | Active project | Active project | None for 3 open advisories |
| Migration cost from AutoMapper | Highest per map, no new dependency | Medium: rewrite profiles as attributes | Lowest: closest to AutoMapper's model | None now, a bigger move later |

When each wins:
- Manual: default. Most projects have tens of maps, not hundreds, and each one is 5 to 15 lines. Nothing to
  learn, nothing to upgrade, the compiler checks it.
- Mapperly: hundreds of mostly 1:1 maps, a team that wants generated code, or the user asks for a
  generator. Keep custom logic in user methods next to the mapper.
- Mapster: only when the user wants to keep a runtime mapper with AutoMapper-like configuration. It
  keeps the runtime checks AutoMapper had.
- Staying on 14.0.0: a short bridge while you migrate, not a destination.
- Paying for AutoMapper: a valid choice for a large codebase with heavy AutoMapper features. Upgrade to a
  fixed version (15.1.4+, 16.3.0+ or 17.x) and set the license key. This skill doesn't cover that upgrade.
