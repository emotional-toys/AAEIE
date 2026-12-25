#!/usr/bin/env bash
# Copyright (c) 2018-2026 Cartheur Research B.V.
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail

repo_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
dataset="${1:-}"

if [[ $# -gt 1 || "$dataset" == "--help" || "$dataset" == "-h" ]]; then
  echo "Usage: ./setup.sh [path-to-ravdess-dataset]"
  echo "The optional dataset path is checked after the synthetic tests."
  [[ $# -le 1 ]] && exit 0 || exit 2
fi
if ! command -v dotnet >/dev/null 2>&1 || ! dotnet --list-sdks | awk '{print $1}' | grep -Eq '^10\.'; then
  echo "Install the .NET 10 SDK before running setup." >&2
  exit 1
fi
if [[ -n "$dataset" && ! -d "$dataset" ]]; then
  echo "Dataset directory not found: $dataset" >&2
  exit 1
fi

dotnet build "$repo_dir/tests/VoiceDetector.Tests.csproj" -m:1
dotnet build "$repo_dir/viewer/EmotionEvidence.Viewer.csproj" -m:1
dotnet run --no-build --project "$repo_dir/tests/VoiceDetector.Tests.csproj"

if [[ -n "$dataset" ]]; then
  echo "Dataset available at: $(realpath "$dataset")"
  echo "To classify a WAV, run:"
  echo "  dotnet run --project voice-cli/VoiceDetector.csproj -- --train-dir <dataset-path> --input-file <wav-path>"
else
  echo "For voice classification, obtain a labeled RAVDESS-style dataset and pass its path with --train-dir."
fi
