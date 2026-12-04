"""Builds a Markdown summary of the Stryker.NET reports written by mutation-testing.sh.

Usage: mutation-summary.py <output directory>    (one sub-directory per project, each with reports/mutation-report.json)

The score follows Stryker: (killed + timeout) / (killed + timeout + survived + no coverage). Ignored mutants and
compile or runtime errors are left out.
"""
import json
import sys
from pathlib import Path

DETECTED = ("Killed", "Timeout")
UNDETECTED = ("Survived", "NoCoverage")
HIGH, LOW = 80, 60


def counts(report: Path) -> dict[str, int]:
    data = json.loads(report.read_text(encoding="utf-8"))
    result: dict[str, int] = {}
    for file in data["files"].values():
        for mutant in file["mutants"]:
            result[mutant["status"]] = result.get(mutant["status"], 0) + 1
    return result


def score(result: dict[str, int]) -> float | None:
    detected = sum(result.get(s, 0) for s in DETECTED)
    valid = detected + sum(result.get(s, 0) for s in UNDETECTED)
    return None if valid == 0 else 100 * detected / valid


def badge(value: float | None) -> str:
    if value is None:
        return "n/a"
    icon = "🟢" if value >= HIGH else "🟡" if value >= LOW else "🔴"
    return f"{icon} {value:.1f}%"


def main(output: Path) -> None:
    rows, total = [], {}
    for report in sorted(output.glob("*/reports/mutation-report.json")):
        project = report.parent.parent.name
        result = counts(report)
        for status, count in result.items():
            total[status] = total.get(status, 0) + count
        rows.append((project, result))

    print(f"Unit tests only; thresholds: 🟢 ≥ {HIGH}%, 🟡 ≥ {LOW}%. Informative: it never fails the build.")
    print()
    print("| Project | Score | Killed | Timeout | Survived | No coverage |")
    print("|---|---:|---:|---:|---:|---:|")
    for project, result in rows:
        name = project.removeprefix(
            "Digihaven.Library.FeatureGate.") if project != "Digihaven.Library.FeatureGate" else "(main)"
        print(f"| {name} | {badge(score(result))} | {result.get('Killed', 0)} | {result.get('Timeout', 0)} "
              f"| {result.get('Survived', 0)} | {result.get('NoCoverage', 0)} |")
    print(f"| **Total** | **{badge(score(total))}** | {total.get('Killed', 0)} | {total.get('Timeout', 0)} "
          f"| {total.get('Survived', 0)} | {total.get('NoCoverage', 0)} |")
    if not rows:
        print()
        print("No report found: see the job log.")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")  # the summary has emoji; Windows consoles default to a legacy code page
    main(Path(sys.argv[1]))
