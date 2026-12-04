#!/usr/bin/env bash
# Fails when a commit in <base>..<head> does not follow Conventional Commits.
# The changelog is generated from these messages: a non-conventional commit would silently be missing from it.
# Usage: check-conventional-commits.sh <base-sha> <head-sha>
set -euo pipefail

base="$1"
head="$2"
pattern='^(feat|fix|perf|refactor|docs?|test|build|ci|chore|style|revert)(\([a-zA-Z0-9._/-]+\))?!?: .+'

# Captured first so that a git failure (unknown revision, shallow clone) stops the script instead of passing silently.
commits="$(git log --no-merges --format='%h %s' "$base..$head")"

invalid=0
while IFS= read -r line; do
  [ -n "$line" ] || continue
  sha="${line%% *}"
  subject="${line#* }"
  if ! printf '%s' "$subject" | grep -Eq "$pattern"; then
    echo "::error title=Non-conventional commit::$sha \"$subject\" must look like 'feat(scope): description' (types: feat, fix, perf, refactor, docs, test, build, ci, chore, style, revert)."
    invalid=$((invalid + 1))
  fi
done <<< "$commits"

if [ "$invalid" -gt 0 ]; then
  echo "$invalid commit(s) do not follow Conventional Commits."
  exit 1
fi

echo "Every commit follows Conventional Commits."
