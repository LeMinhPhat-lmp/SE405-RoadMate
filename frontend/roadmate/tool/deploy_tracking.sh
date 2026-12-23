#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

mode="${1:-deploy}"
case "$mode" in
  build|--dry-run|deploy) ;;
  *) echo 'Usage: bash tool/deploy_tracking.sh [build|--dry-run|deploy]' >&2; exit 2 ;;
esac

api="${ROAD_MATE_API_URL:-https://se405--roadmate-api--ljblxjftqwc2.code.run/api/v1}"
api="${api%/}"
if [[ ! "$api" =~ ^https://[A-Za-z0-9.-]+(:[0-9]+)?/api/v1$ ]]; then
  echo 'ROAD_MATE_API_URL must be an absolute HTTPS URL ending in /api/v1.' >&2
  exit 2
fi

# Keep the production assets separate from the local proxy/demo build.
if [[ ! -f .dart_tool/package_config.json ]]; then flutter pub get; fi
flutter build web --release --no-pub --no-web-resources-cdn --no-wasm-dry-run \
  --output=build/tracking-web \
  --dart-define=ROAD_MATE_TRACKING_ONLY=true \
  --dart-define="ROAD_MATE_API_URL=$api"

for file in index.html main.dart.js _headers; do
  test -s "build/tracking-web/$file" || { echo "Missing viewer asset: $file" >&2; exit 1; }
done
if [[ "$mode" == build ]]; then exit 0; fi

args=(deploy --config wrangler.jsonc)
if [[ "$mode" == --dry-run ]]; then args+=(--dry-run); fi
exec npx --yes wrangler@4.177.0 "${args[@]}"
