# MediatR licensing: the facts

Checked on 2026-11-30 against nuget.org, mediatr.io, the MediatR GitHub repository and the July 2025
launch post by the author. Licenses change: re-check the links below before you quote numbers to a team.

## What changed and when

| Fact | Value |
|---|---|
| Last Apache-2.0 release | MediatR **12.5.0**, published 2025-04-01 (nuget.org shows license `Apache-2.0`) |
| First commercial release | MediatR **13.0.0**, published 2025-07-02, with the "commercial editions launch" post the same day |
| Current release at the time of writing | 15.0.0, published 2026-11-12 (14.0.0 came out 2025-12-03) |
| Package license field | 12.5.0: `Apache-2.0` expression. 13.0.0+: `LICENSE.md` file |
| License of 13.0 and later | Dual: Reciprocal Public License 1.5 (RPL-1.5) **or** the Lucky Penny Software commercial license |
| `MediatR.Contracts` | Still 2.0.1 (2023-02-22), Apache-2.0, no dependencies. Every MediatR version depends on `>= 2.0.1 < 3.0.0` |
| Older packages | Stay on nuget.org under the license they shipped with |

RPL-1.5 is a reciprocal (copyleft-style) license: if you don't want to release the source of the software
you build with it, you need the commercial license. Read it with your legal team; don't paraphrase it
as "free".

## Who needs a paid license (13.0+)

The free Community edition covers (all must hold, per mediatr.io):
- annual gross revenue, or non-profit budget, under USD 5,000,000;
- no more than USD 10,000,000 in outside capital (private equity, venture capital);
- not a government or quasi-government entity;
- not a university using it for institutional software.

Non-production environments and classroom use are also free (launch post). Everyone else needs a paid
subscription. Tiers are by team size (Standard 1 to 10 developers, Professional 11 to 50, Enterprise
unlimited), monthly or yearly; check mediatr.io for current prices.

## How enforcement works (13.0+)

- A license key is set with `cfg.LicenseKey = "..."` in `AddMediatR`, or (current versions) the
  `MEDIATR_LICENSE_KEY` or `LUCKYPENNY_LICENSE_KEY` environment variables.
- Community keys are issued for 12 months; confirm eligibility each year.
- No license server and no runtime limits. Without a valid key the library logs
  "You do not have a valid license key for the Lucky Penny software MediatR" at Warning
  (logger category `LuckyPennySoftware.MediatR.License`); an expired key logs errors.
- 13.0+ also pulls in `Microsoft.IdentityModel.JsonWebTokens` (used to validate the key). 12.5.0 does not.

## Staying on 12.5.0 is a valid choice

- 12.5.0 is Apache-2.0, has no license key, targets `net6.0` and `netstandard2.0`, and works on .NET 10
  (a sample solution with behaviors and notifications built clean on SDK 10.0.401 with it).
- Pin it so a bulk update can't move you to 13+ by accident: `Version="[12.5.0]"` in the
  `PackageReference`, or the same exact range in `Directory.Packages.props`.
- Trade-off: no more fixes or features on the free line. Fine for a stable app; plan the removal if
  the app will live for years or you need a fix.
- Upgrading to 13+ and buying a license (or qualifying for Community) is also valid. Removal is a
  design choice (explicit handlers, easier navigation, fewer moving parts), not a legal requirement.

## Sources

- https://www.jimmybogard.com/automapper-and-mediatr-commercial-editions-launch-today/ (2025-07-02)
- https://mediatr.io/ (Community edition criteria, tiers, enforcement)
- https://www.nuget.org/packages/MediatR/12.5.0 (Apache-2.0, 2025-04-01)
- https://www.nuget.org/packages/MediatR (version history, 13.0.0 on 2025-07-02)
- https://www.nuget.org/packages/MediatR.Contracts (2.0.1, Apache-2.0)
- https://github.com/LuckyPennySoftware/MediatR (LICENSE.md: RPL-1.5 or commercial)
