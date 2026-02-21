#!/usr/bin/env bash
set -euo pipefail
PORT="${1:-5050}"
cd "$(dirname "$0")/.."
dotnet run --project MachiKoro.Server -- "$PORT"
