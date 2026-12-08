#!/usr/bin/env bash
# Runs every test, measures line coverage of the service's own assemblies (coverage.runsettings)
# and fails when it is below the minimum. Used by continuous integration and before every commit.
#
# Usage: scripts/check-coverage.sh [minimum percentage, default 80] [extra dotnet test arguments]
set -euo pipefail

minimum="${1:-80}"
shift || true
results="TestResults/coverage"

rm -rf "$results"
dotnet test WorkItemTracker.sln --settings coverage.runsettings --collect "Code Coverage" \
  --results-directory "$results" "$@"

mapfile -t reports < <(find "$results" -name '*.cobertura.xml')
if [ "${#reports[@]}" -ne 1 ]; then
  echo "Expected one merged coverage report, found ${#reports[@]} in $results." >&2
  exit 1
fi
report="${reports[0]}"

# The root element holds the merged totals: <coverage line-rate="..." lines-covered="..." lines-valid="...">.
root=$(grep -m 1 -o '<coverage [^>]*>' "$report")
covered=$(sed -E 's/.*lines-covered="([0-9]+)".*/\1/' <<< "$root")
valid=$(sed -E 's/.*lines-valid="([0-9]+)".*/\1/' <<< "$root")
percentage=$(awk -v c="$covered" -v v="$valid" 'BEGIN { printf "%.1f", (v == 0 ? 0 : 100 * c / v) }')

message="Line coverage: $percentage% ($covered of $valid lines), minimum $minimum%."
echo "$message"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  echo "$message" >> "$GITHUB_STEP_SUMMARY"
fi

if awk -v p="$percentage" -v m="$minimum" 'BEGIN { exit !(p < m) }'; then
  echo "Coverage is below the minimum. Add tests for the new code; do not lower the minimum." >&2
  exit 1
fi
