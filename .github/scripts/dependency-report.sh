#!/usr/bin/env bash
# Builds a Markdown dependency report:
#   - architecture (layer dependency) test results, read from the TRX files
#   - vulnerable packages (direct and transitive)
#   - deprecated packages (direct and transitive)
#   - outdated packages (direct)
# Usage: dependency-report.sh <output.md>
# Writes "vulnerable=<count>" to $GITHUB_OUTPUT when it is set. Requires jq.
set -euo pipefail

output="${1:-dependency-report.md}"
solution="Digihaven.Library.FeatureGate.slnx"
work="$(mktemp -d)"

dotnet list "$solution" package --vulnerable --include-transitive --format json > "$work/vulnerable.json"
dotnet list "$solution" package --deprecated --include-transitive --format json > "$work/deprecated.json"
dotnet list "$solution" package --outdated --format json > "$work/outdated.json"

# Common jq prelude: one object per (project, framework, package).
packages='
  .projects[]
  | (.path | split("/") | last | sub("\\.csproj$"; "")) as $project
  | .frameworks[]?
  | .framework as $framework
  | ((.topLevelPackages // []) | map(. + {scope: "direct"})) + ((.transitivePackages // []) | map(. + {scope: "transitive"}))
  | .[]
  | . + {project: $project, framework: $framework}'

vulnerable_rows="$(jq -r "[ $packages | .vulnerabilities[]? as \$v
  | \"| \(.project) | \(.framework) | \(.id) | \(.resolvedVersion) | \(.scope) | \(\$v.severity) | [advisory](\(\$v.advisoryurl)) |\" ] | unique | .[]" "$work/vulnerable.json")"

deprecated_rows="$(jq -r "[ $packages | select(.deprecationReasons != null)
  | \"| \(.project) | \(.id) | \(.resolvedVersion) | \(.scope) | \(.deprecationReasons | join(\", \")) | \(.alternativePackage.id // \"-\") |\" ] | unique | .[]" "$work/deprecated.json")"

outdated_rows="$(jq -r "[ $packages | select(.scope == \"direct\" and .latestVersion != null)
  | \"| \(.project) | \(.id) | \(.resolvedVersion) | \(.latestVersion) |\" ] | unique | .[]" "$work/outdated.json")"

count_rows() { if [ -z "$1" ]; then echo 0; else printf '%s\n' "$1" | wc -l | tr -d ' '; fi; }
vulnerable_count="$(count_rows "$vulnerable_rows")"
deprecated_count="$(count_rows "$deprecated_rows")"
outdated_count="$(count_rows "$outdated_rows")"

# Architecture tests: TRX files of the ArchitectureTests project, one per target framework.
architecture_rows=""
for trx in tests/Digihaven.Library.FeatureGate.ArchitectureTests/TestResults/*.trx; do
  [ -e "$trx" ] || continue
  counters="$(grep -o '<Counters [^>]*>' "$trx" | head -1)"
  attr() { printf '%s' "$counters" | sed -n "s/.* $1=\"\([0-9]*\)\".*/\1/p"; }
  framework="$(grep -o 'net[0-9][0-9]*\.[0-9]' "$trx" | head -1 || true)"
  failed="$(attr failed)"
  status=$([ "${failed:-0}" = "0" ] && echo "✅" || echo "❌")
  architecture_rows+="| ${framework:-?} | $(attr total) | $(attr passed) | ${failed:-0} | $status |"$'\n'
done

{
  echo "## 🧩 Dependency report"
  echo
  echo "### Architecture (layer dependency) tests"
  if [ -n "$architecture_rows" ]; then
    echo "| Framework | Total | Passed | Failed | |"
    echo "|---|---|---|---|---|"
    printf '%s' "$architecture_rows"
  else
    echo "_No architecture test results found._"
  fi
  echo
  echo "### Vulnerable packages: $vulnerable_count"
  if [ "$vulnerable_count" -gt 0 ]; then
    echo "| Project | Framework | Package | Version | Scope | Severity | Advisory |"
    echo "|---|---|---|---|---|---|---|"
    printf '%s\n' "$vulnerable_rows"
  else
    echo "✅ No known vulnerability."
  fi
  echo
  echo "### Deprecated packages: $deprecated_count"
  if [ "$deprecated_count" -gt 0 ]; then
    echo "| Project | Package | Version | Scope | Reasons | Alternative |"
    echo "|---|---|---|---|---|---|"
    printf '%s\n' "$deprecated_rows"
  else
    echo "✅ No deprecated package."
  fi
  echo
  echo "<details><summary>Outdated direct packages: $outdated_count</summary>"
  echo
  if [ "$outdated_count" -gt 0 ]; then
    echo "| Project | Package | Current | Latest |"
    echo "|---|---|---|---|"
    printf '%s\n' "$outdated_rows"
  else
    echo "Everything is up to date."
  fi
  echo
  echo "</details>"
} > "$output"

if [ -n "${GITHUB_OUTPUT:-}" ]; then
  echo "vulnerable=$vulnerable_count" >> "$GITHUB_OUTPUT"
fi

echo "Dependency report written to $output (vulnerable: $vulnerable_count, deprecated: $deprecated_count, outdated: $outdated_count)."
