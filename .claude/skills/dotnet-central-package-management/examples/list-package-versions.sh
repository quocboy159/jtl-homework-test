#!/usr/bin/env bash
# List every PackageReference with its version across a repo, then the packages that have more than one version.
# Usage: bash list-package-versions.sh [repo-root]
# Works with BSD (macOS) and GNU tools. Run it before moving to Directory.Packages.props.
set -euo pipefail

root="${1:-.}"
out="$(mktemp)"

find "$root" \( -name bin -o -name obj -o -name node_modules -o -name .git \) -prune -o \
  \( -name '*.csproj' -o -name '*.fsproj' -o -name '*.vbproj' -o -name '*.props' -o -name '*.targets' \) -type f -print |
while IFS= read -r file; do
  # Attribute form, any attribute order: <PackageReference Include="X" Version="1.2.3" />
  grep -oE '<(PackageReference|PackageVersion|GlobalPackageReference)[[:space:]][^>]*>' "$file" |
  while IFS= read -r tag; do
    name=$(printf '%s\n' "$tag" | sed -nE 's/.*(Include|Update)="([^"]+)".*/\2/p')
    version=$(printf '%s\n' "$tag" | sed -nE 's/.*[[:space:]]Version="([^"]+)".*/\1/p')
    override=$(printf '%s\n' "$tag" | sed -nE 's/.*VersionOverride="([^"]+)".*/\1/p')
    [ -n "$override" ] && version="override:$override"
    printf '%s\t%s\t%s\n' "$name" "${version:-none}" "$file"
  done || true
done > "$out"

echo "== Package references (name, version, file). 'none' = no Version attribute: check for a <Version> child element"
sort -f "$out" | column -t -s "$(printf '\t')"

echo
echo "== Child <Version> elements (not covered by the table above)"
find "$root" \( -name bin -o -name obj \) -prune -o -name '*.csproj' -type f -print0 |
  xargs -0 grep -nE '^[[:space:]]*<Version>[^<]+</Version>' || echo "(none)"

echo
echo "== Packages with more than one version (resolve each to one version before the move)"
awk -F '\t' '$2 != "none" { print tolower($1) "\t" $2 }' "$out" | sort -u |
  awk -F '\t' '{ n[$1]++; v[$1] = v[$1] " " $2 } END { for (p in n) if (n[p] > 1) print p ":" v[p] }' | sort ||
  true

rm -f "$out"
