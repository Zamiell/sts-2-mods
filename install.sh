#!/usr/bin/env bash
# Install every mod: runs each top-level */install.sh, passing arguments through.
set -euo pipefail

cd "$(dirname "$0")"

failed=()
for script in */install.sh; do
  mod="${script%/install.sh}"
  echo "==> Installing $mod"
  if ! "./$script" "$@"; then
    failed+=("$mod")
  fi
done

if ((${#failed[@]})); then
  echo "Failed to install: ${failed[*]}" >&2
  exit 1
fi
echo "All mods installed."
