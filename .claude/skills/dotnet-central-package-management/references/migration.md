# Migration: from versions in every csproj to Central Package Management

Validated on a 4-project solution with SDK 10.0.401: the recipe below turned the "before" solution into one that
restores, builds with warnings as errors and passes its tests.

## 1. Inventory

```bash
bash examples/list-package-versions.sh .            # no restore needed, reads the XML
dotnet package list --format json > packages.json   # after a restore: what MSBuild actually evaluates
```

The script prints three blocks:
- every `PackageReference`, `PackageVersion` and `GlobalPackageReference` with its version and file
  (attribute order doesn't matter, `VersionOverride` shows as `override:x`);
- `<Version>` child elements (multi-line references) that the table shows as `none`;
- package ids with more than one version, case-insensitive.

The JSON variant also sees versions that come from imported `.props`/`.targets` files and conditions. Conflicts:

```bash
jq -r '[.projects[].frameworks[]?.topLevelPackages[]? | {id: (.id|ascii_downcase), v: .requestedVersion}]
  | group_by(.id) | map(select((map(.v)|unique|length) > 1))[] | "\(.[0].id): \(map(.v)|unique|join(" "))"' packages.json
```

Also look for, and write down before touching anything:
- floating versions (`8.*`) and ranges (`[1.0,2.0)`): CPM accepts them in `PackageVersion`, but decide if you want them;
- `Condition` on a `PackageReference` (usually per target framework): keep the condition on the reference, or
  use a conditional `PackageVersion` (see `cpm-features.md`);
- `packages.config` projects: CPM needs `PackageReference`. Migrate those first;
- `PackageReference Update=...` in shared `.props`/`.targets` files: move their versions too;
- implicit references added by an SDK (`IsImplicitlyDefined`): never add a `PackageVersion` for them (NU1009).

## 2. Resolve conflicts (own commit, before CPM)

| Situation | Action |
|---|---|
| Same major, different minor/patch | Use the highest version already in the repo |
| Package also in the shared framework (`Microsoft.Extensions.*` in a web project or with `FrameworkReference Microsoft.AspNetCore.App`) | Delete the reference: .NET 10 reports NU1510 for it |
| Different majors | Stop. Ask whether to upgrade the old projects now (own PR) or keep a documented `VersionOverride` |
| A project pinned low on purpose (bug, breaking change) | `VersionOverride` with a comment: why, issue link, when to remove |

Raising a version in a lower layer can raise NU1605 (downgrade) in projects above it if they pinned lower; fix those
in the same commit. Build and test after this commit, before CPM exists.

## 3. Create the files

```bash
dotnet new packagesprops     # Directory.Packages.props with ManagePackageVersionsCentrally
dotnet new buildprops        # empty Directory.Build.props
```

Fill `Directory.Packages.props` with one `PackageVersion` per package from the inventory, grouped with
`ItemGroup Label="..."` and sorted. Start from `examples/Directory.Packages.props`.

## 4. Strip versions from the project files

```bash
find . -name '*.csproj' -not -path '*/obj/*' -print0 | xargs -0 perl -0pi -e '
  s/(<PackageReference\b[^>]*?)\s+Version="[^"]*"/$1/g;
  s/\n[ \t]*<Version>[^<]*<\/Version>[ \t]*(?=\n)//g;'
```

- Works with GNU and BSD tools (perl instead of `sed -i`). `VersionOverride` is not touched.
- `PrivateAssets`, `IncludeAssets`, `Aliases`, `NoWarn`, `GeneratePathProperty` and conditions stay on the reference.
- Review the diff by hand. A csproj that used `$(SomeVersion)` properties: move the value to `Directory.Packages.props`
  and delete the property.

Commit 3 (shared properties) uses the same approach. Remove only properties whose value is now in
`Directory.Build.props`, then empty `PropertyGroup`s:

```bash
find . -name '*.csproj' -not -path '*/obj/*' -print0 | xargs -0 perl -0pi -e '
  s/\n[ \t]*<(TargetFramework|Nullable|ImplicitUsings)>[^<]*<\/\1>[ \t]*(?=\n)//g;
  s/\n[ \t]*<PropertyGroup>\s*<\/PropertyGroup>[ \t]*\n\n?/\n/g;'
```

Don't remove `TargetFramework` from a project whose value differs (a `netstandard2.0` library, a multi-target
project). Multi-target projects need `<TargetFramework></TargetFramework>` next to their `TargetFrameworks`, or the
value from `Directory.Build.props` wins silently.

## 5. Check that nothing changed

```bash
dotnet package list --include-transitive --format json > after.json   # compare with the same command before
dotnet build -warnaserror && dotnet test
```

For the CPM-only commit, top-level and transitive versions must be identical to the commit before it. A difference
means a version was typed wrong or a conditional reference lost its condition.

## 6. Follow-ups the move breaks

- **Dockerfiles** that copy `*.csproj` files and run `dotnet restore` for layer caching: also copy
  `Directory.Build.props`, `Directory.Packages.props`, nested `Directory.*.props`, `global.json` and `nuget.config`
  before the restore. Without them restore fails with NU1015 (versions missing) or NETSDK1013 (TargetFramework empty).
  Check `.dockerignore` doesn't exclude them.
- **CI cache keys** built from `hashFiles('**/*.csproj')`: add `Directory.Packages.props` (and lock files if used).
- **Lock files** (`RestorePackagesWithLockFile`): regenerate once after the move and commit them in the same PR.
  Turning on transitive pinning or package pruning changes their content.
- **Tools that edit versions** (IDE package manager, `dotnet package add/update`, Dependabot, Renovate) now edit
  `Directory.Packages.props`. Tell the team: `dotnet package add X --version Y` rewrites the central version for every
  project.

## Commit plan

1. Conflicts resolved, redundant references removed. Build, test.
2. `Directory.Packages.props` + versions stripped. Restore graph identical. Build, test.
3. `Directory.Build.props`, `tests/Directory.Build.props`, duplicated properties removed. Build, test.
4. `TreatWarningsAsErrors`, `AnalysisLevel`/`AnalysisMode`, `EnforceCodeStyleInBuild`, analyzers. Fix or baseline.
5. Separate PRs: version bumps, `AnalysisMode All`, target framework upgrade.
