#!/usr/bin/env bash
# Print a Mermaid flowchart of project references for a .NET solution.
# Usage: bash project-graph.sh path/to/App.sln   (or .slnx)
# Uses MSBuild evaluation, so references from Directory.Build.props and conditions are included.
# Needs only the .NET SDK and bash 3.2+. Read-only: it runs no build and writes no files.
set -euo pipefail

sln="${1:?usage: project-graph.sh <solution file>}"
root="$(cd "$(dirname "$sln")" && pwd)"

node_id() { echo "$1" | sed 's/[^A-Za-z0-9]/_/g'; }

echo '```mermaid'
echo 'flowchart LR'

dotnet sln "$sln" list | tail -n +3 | tr '\\' '/' | while read -r rel; do
	[[ "$rel" == *proj ]] || continue
	name="$(basename "$rel" | sed 's/\.[a-z]*proj$//')"
	echo "    $(node_id "$name")[\"$name\"]"
	dotnet msbuild "$root/$rel" -getItem:ProjectReference </dev/null 2>/dev/null \
		| { grep '"Filename":' || true; } \
		| sed 's/.*"Filename": "\(.*\)".*/\1/' \
		| sort -u \
		| while read -r dep; do
			echo "    $(node_id "$name") --> $(node_id "$dep")"
		done
done

echo '```'
