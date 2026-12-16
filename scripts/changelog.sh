#!/usr/bin/env bash
# Prints the CHANGELOG.md section of a version, without its title. Fails if there is none.
# Usage: scripts/changelog.sh <version>
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)

# Command substitution drops the trailing blank lines, sed the leading one.
section=$(awk -v title="## [${1:?usage: $0 <version>}]" '
    /^\[[^]]*\]: / { exit }
    /^## / { found = index($0, title) == 1; next }
    found' "$root/CHANGELOG.md" | sed '/./,$!d')
if [[ -z "$section" ]]; then
    echo "CHANGELOG.md has no section for version $1" >&2
    exit 1
fi
printf '%s\n' "$section"
