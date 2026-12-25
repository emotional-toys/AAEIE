#!/usr/bin/env bash
# Copyright (c) 2018-2026 Cartheur Research B.V.
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$SCRIPT_DIR/EmotionEvidence.Viewer.csproj"

DEFAULT_ROOT="$SCRIPT_DIR/../artifacts/emotion-evidence"

print_usage() {
  echo "Usage:"
  echo "  $0 <bundle-path>"
  echo "  $0 --latest [bundle-root]"
}

resolve_latest_bundle() {
  local root="$1"
  mapfile -t bundles < <(find "$root" -maxdepth 1 -mindepth 1 -type d -name "emotion-evidence-*" -printf "%T@ %p\n" | sort -nr | cut -d ' ' -f 2-)
  if [[ "${#bundles[@]}" -eq 0 ]]; then
    return 1
  fi
  printf '%s\n' "${bundles[0]}"
  return 0
}

print_bundle_index() {
  local root="$1"
  mapfile -t bundles < <(find "$root" -maxdepth 1 -mindepth 1 -type d -name "emotion-evidence-*" -printf "%T@ %p\n" | sort -nr | cut -d ' ' -f 2-)
  if [[ "${#bundles[@]}" -eq 0 ]]; then
    echo "No emotion evidence bundles found under: $root"
    return
  fi
  echo "Available bundles (newest first):"
  local max=5
  local count=0
  for bundle in "${bundles[@]}"; do
    echo "  - $bundle"
    count=$((count + 1))
    if [[ "$count" -ge "$max" ]]; then
      break
    fi
  done
}

if [[ $# -lt 1 ]]; then
  print_usage
  exit 2
fi

if [[ "$1" == "--latest" ]]; then
  ROOT_PATH="${2:-$DEFAULT_ROOT}"
  if [[ ! -d "$ROOT_PATH" ]]; then
    echo "Bundle root directory not found: $ROOT_PATH" >&2
    exit 2
  fi
  ROOT_PATH="$(realpath "$ROOT_PATH")"
  if ! BUNDLE_PATH="$(resolve_latest_bundle "$ROOT_PATH")"; then
    echo "No emotion evidence bundles found in: $ROOT_PATH" >&2
    exit 2
  fi
  print_bundle_index "$ROOT_PATH"
else
  BUNDLE_PATH="$(realpath "$1")"
fi

REPORT_PATH="$BUNDLE_PATH/viewer-report.html"

if [[ ! -d "$BUNDLE_PATH" ]]; then
  echo "Bundle directory not found: $BUNDLE_PATH" >&2
  exit 2
fi

dotnet build "$PROJECT"
dotnet run --no-build --project "$PROJECT" -- --bundle "$BUNDLE_PATH" --strict

if [[ ! -f "$REPORT_PATH" ]]; then
  echo "Viewer report was not created: $REPORT_PATH" >&2
  exit 3
fi

xdg-open "$REPORT_PATH" >/dev/null 2>&1 &
echo "Opened: $REPORT_PATH"
