#!/usr/bin/env bash
# Mutation testing with Stryker.NET: mutates every library project (src/) and runs the unit tests against each mutant.
#
# - One Stryker run per project: in solution mode, Stryker can't restrict the test projects, and the integration tests
#   are timing-based (flaky mutants) and slow.
# - MutationTesting=true switches the test projects to the Microsoft Testing Platform flavour of xUnit v3, which the
#   Stryker "mtp" runner needs (tests/Directory.Build.props). MSBuild reads environment variables as properties.
# - Writes one report per project under <output>/<project>/reports/ (html, json, markdown) and a Markdown summary to
#   <output>/summary.md. Informative: a project that Stryker can't run is reported as a warning, never a failure.
#
# Usage (from the repository root): .github/scripts/mutation-testing.sh [output directory] [project name filter]
set -euo pipefail

output="$(realpath -m "${1:-StrykerOutput}")"
filter="${2:-}"
python="${PYTHON:-python3}"
export MutationTesting=true

dotnet tool restore
mkdir -p "$output"

projects="$(find src -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' -exec basename {} .csproj \; | sort)"
cd tests/Digihaven.Library.FeatureGate.UnitTests

for project in $projects; do
  if [ -n "$filter" ] && [[ "$project" != *"$filter"* ]]; then
    continue
  fi

  echo "::group::Stryker.NET: $project"
  if ! dotnet stryker --test-runner mtp --project "$project.csproj" --output "$output/$project"; then
    echo "::warning::Stryker.NET could not run on $project; see the log above."
  fi
  echo "::endgroup::"
done

cd - > /dev/null
"$python" .github/scripts/mutation-summary.py "$output" > "$output/summary.md"
cat "$output/summary.md"
