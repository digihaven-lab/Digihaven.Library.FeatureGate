#!/usr/bin/env bash
# Checks the packages packed by the release pipeline before they are published:
#   - the main package bundles the dll and xml of every project of src/ except src/Extensions, for each target
#     framework, and depends on no Digihaven package (its inner projects are bundled, never dependencies);
#   - each extension package (one per project of src/Extensions) holds only its own dll and xml, and depends on exactly
#     the main package at the same version;
#   - every package holds LICENSE.md at its root and declares it as its licence file, never as a licence expression
#     (nuget.org rejects expressions that are not OSI/FSF approved, such as PolyForm-Small-Business-1.0.0);
#   - there is no other package.
#
# Usage: check-packages.sh <packages directory> <version>     (run from the repository root)
set -euo pipefail

dir="$1"
version="$2"
main_id="Digihaven.Library.FeatureGate"
tfms="net9.0 net10.0"
status=0

error() {
  echo "::error::$*"
  status=1
}

projects() {
  find "$@" -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' -exec basename {} .csproj \; | sort
}

nuspec_dependencies() {
  unzip -p "$1" '*.nuspec' | grep -o 'dependency id="Digihaven[^"]*" version="[^"]*"' | sort -u || true
}

check_license() {
  local package="$1" licenses
  unzip -Z1 "$package" | grep -qx 'LICENSE.md' || error "$package is missing LICENSE.md at its root."
  licenses="$(unzip -p "$package" '*.nuspec' | grep -o '<license [^>]*>[^<]*</license>' || true)"
  [ "$licenses" = '<license type="file">LICENSE.md</license>' ] \
    || error "$package must declare <license type=\"file\">LICENSE.md</license> (nuget.org rejects non-OSI licence expressions), found: ${licenses:-nothing}"
}

# --- Main package ---------------------------------------------------------------------------------------------------
main="$dir/$main_id.$version.nupkg"
if [ ! -f "$main" ]; then
  echo "::error::$main is missing."
  exit 1
fi

bundled="$(find src -name '*.csproj' -not -path 'src/Extensions/*' -not -path '*/bin/*' -not -path '*/obj/*' -exec basename {} .csproj \; | sort)"
content="$(unzip -Z1 "$main")"
for tfm in $tfms; do
  for assembly in $bundled; do
    for extension in dll xml; do
      grep -qx "lib/$tfm/$assembly.$extension" <<< "$content" || error "$main is missing lib/$tfm/$assembly.$extension"
    done
  done
done

if [ -n "$(nuspec_dependencies "$main")" ]; then
  error "$main declares a dependency on a Digihaven package: $(nuspec_dependencies "$main")"
fi

check_license "$main"

# --- Extension packages ---------------------------------------------------------------------------------------------
extensions=""
if [ -d src/Extensions ]; then
  extensions="$(projects src/Extensions)"
fi

for id in $extensions; do
  package="$dir/$id.$version.nupkg"
  if [ ! -f "$package" ]; then
    error "$package is missing."
    continue
  fi

  content="$(unzip -Z1 "$package")"
  for tfm in $tfms; do
    for extension in dll xml; do
      grep -qx "lib/$tfm/$id.$extension" <<< "$content" || error "$package is missing lib/$tfm/$id.$extension"
    done

    others="$(grep -E "^lib/$tfm/.*\.dll$" <<< "$content" | grep -vx "lib/$tfm/$id.dll" || true)"
    [ -z "$others" ] || error "$package bundles other assemblies: $others"
  done

  dependencies="$(nuspec_dependencies "$package")"
  expected="dependency id=\"$main_id\" version=\"$version\""
  [ "$dependencies" = "$expected" ] || error "$package must depend on exactly $main_id $version, found: ${dependencies:-nothing}"

  check_license "$package"
done

# --- Nothing else ---------------------------------------------------------------------------------------------------
expected_count=$((1 + $(wc -w <<< "$extensions")))
actual_count="$(find "$dir" -maxdepth 1 -name '*.nupkg' | wc -l)"
[ "$actual_count" -eq "$expected_count" ] || error "Expected $expected_count packages in $dir, found $actual_count."

if [ "$status" -eq 0 ]; then
  echo "$actual_count packages checked: $main_id and $(wc -w <<< "$extensions") extension(s), version $version."
fi
exit $status
