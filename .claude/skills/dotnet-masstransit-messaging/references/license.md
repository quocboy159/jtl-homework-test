# MassTransit license and v8 end of support

Facts that age. Checked Nov 12, 2026 against the nuget.org registration API, https://massient.com and
https://massient.com/license. Re-check before repeating them to a user. No legal advice: the user's
company decides.

## Versions on nuget.org

| Version | Published | License | net10.0 assets |
|---|---|---|---|
| 8.5.2 | Aug 7, 2025 | Apache-2.0 | No (runs on net10.0 through the net9.0 assets) |
| 8.5.6 | Nov 25, 2025 | Apache-2.0 | Yes, first 8.x with them |
| 8.5.12 | Oct 21, 2026 | Apache-2.0 | Yes, latest 8.x |
| 9.0.0 | Jan 6, 2026 | https://massient.com/license (commercial) | Yes |
| 9.2.6 | Nov 10, 2026 | https://massient.com/license (commercial) | Yes, latest 9.x |

The same versions exist for `MassTransit.RabbitMQ` and `MassTransit.Azure.ServiceBus.Core`.

## What the official pages say

- massient.com: "Support for v8 ends December 31, 2026." v9 and later need a MassTransit license.
- massient.com/license (last updated Sep 17, 2026): v8 and earlier "remain free and open source under
  their original licenses", and the agreement does not support them.
- If a v9 subscription lapses, the licensee keeps the last version released during the subscription.
- Tiers: Single Line (one product line) and Multiple Line. The page shows no amounts; older blog posts
  quote prices that are no longer on the official page, so don't repeat them.
- 100% discount, without commercial support, for organizations under US$1M gross annual revenue
  (startup) or under US$1M annual expenses (nonprofit). The organization applies; it is not automatic.

## Measured: v9 without a license (Nov 12, 2026)

A console host with `MassTransit` 9.2.6, the in-memory transport and no license fails at
`host.StartAsync()` in both Production and Development:

```
MassTransit.ConfigurationException: The bus configuration is invalid:
[Failure] License must be specified with SetLicense/SetLicenseLocation or by setting the
MT_LICENSE/MT_LICENSE_PATH environment variables.
```

So a floating `*`, or a bot PR that bumps a plain `Version="8.5.12"` to 9.x, breaks every service at
startup, test hosts included. `8.*` stays on v8 but still floats: each restore can bring a different
build. The range below makes the move to v9 a decision. This skill does not cover v9 setup.

## What the skill does with this

- Pin `[8.5.12,9.0.0)` on every MassTransit package, in `Directory.Packages.props` or the csproj.
  NuGet resolves the lowest version in range, so the range keeps 8.5.12 and blocks 9.x.
- Add an ignore rule for 9.x to the update bot:

```yaml
# .github/dependabot.yml (inside the nuget update entry)
ignore:
  - dependency-name: "MassTransit*"
    versions: [">= 9.0.0"]
```

```json
// renovate.json
{ "packageRules": [ { "matchPackageNames": ["MassTransit*"], "allowedVersions": "<9.0.0" } ] }
```

- Tell the user in one dated line: v8 is free (Apache-2.0) and unsupported from Jan 1, 2027; v9 is
  commercial. Then list the exits below. Don't decide for them.

## Exit options

| Option | What it means | Next step |
|---|---|---|
| Stay on v8, pinned | Free, works, no fixes or security patches from the vendor after Dec 31, 2026 | Pin, watch advisories, plan a review date |
| Buy v9 (or the startup/nonprofit discount) | Supported, license key in every host | massient.com; set the key per the vendor docs |
| Wolverine | MIT, RabbitMQ and Azure Service Bus, can read MassTransit messages during a move | `dotnet-wolverine-messaging` |
| Dapr pub/sub | Sidecar, broker set by a component file, no .NET messaging library | `dotnet-dapr-pubsub` |
| Raw broker client | `RabbitMQ.Client` or `Azure.Messaging.ServiceBus` directly | You own topology, retry, error queues, serialization and tracing |

Moving one service at a time works: the wire format is JSON with a MassTransit envelope, and
Wolverine reads it with its MassTransit interop.
