#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-demo}" in
  demo) args=(--demo) ;;
  live)
    export ROAD_MATE_API_URL="${ROAD_MATE_API_URL:-https://se405--roadmate-api--ljblxjftqwc2.code.run/api/v1}"
    args=() ;;
  build) ;;
  *) echo 'Usage: bash tool/tracking.sh [demo|live|build]' >&2; exit 2 ;;
esac
if [[ ! -f .dart_tool/package_config.json ]]; then flutter pub get; fi
flutter build web --no-pub --no-web-resources-cdn --no-wasm-dry-run \
  --dart-define=ROAD_MATE_TRACKING_ONLY=true --dart-define=ROAD_MATE_API_URL=/api/v1
if [[ "${1:-demo}" != build ]]; then
  exec python3 tool/preview_tracking.py "${args[@]}"
fi
