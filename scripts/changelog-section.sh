#!/usr/bin/env bash
# Print the CHANGELOG.md section for one version (without its heading). Fails if there isn't one.
#   scripts/changelog-section.sh 1.2.3
set -euo pipefail
version="${1:?usage: $0 <version>}"
changelog="$(dirname "$0")/../CHANGELOG.md"
section="$(awk -v v="$version" '
  /^## \[/ { if (found) exit; if (index($0, "## [" v "]") == 1) { found = 1; next } }
  /^\[[^]]+\]: / { if (found) exit }
  found { print }
' "$changelog" | sed -e '/./,$!d' | sed -e :a -e '/^\n*$/{$d;N;ba' -e '}')"
if [[ -z "$section" ]]; then
  echo "CHANGELOG.md has no entry for $version" >&2
  exit 1
fi
printf '%s\n' "$section"
