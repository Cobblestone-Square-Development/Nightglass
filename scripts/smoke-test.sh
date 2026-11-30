#!/usr/bin/env bash
# Start a Nightglass image and check it really serves the game: /health answers (with the expected version,
# if given), the page loads, and every script and stylesheet it references is served.
#   scripts/smoke-test.sh nightglass:test [1.2.3]
set -euo pipefail
image="${1:?usage: $0 <image> [expected-version]}"
expected="${2:-}"
port="${SMOKE_PORT:-18080}"
name="nightglass-smoke-$$"
base="http://127.0.0.1:$port"

cleanup() { docker rm -f "$name" >/dev/null 2>&1 || true; }
trap cleanup EXIT
fail() { echo "smoke test failed: $*" >&2; echo "--- container logs ---" >&2; docker logs "$name" >&2 || true; exit 1; }

docker run -d --name "$name" -p "127.0.0.1:$port:8080" "$image" >/dev/null

health=""
for _ in $(seq 1 60); do
  health="$(curl -fsS "$base/health" 2>/dev/null)" && break
  [[ "$(docker inspect -f '{{.State.Running}}' "$name")" == true ]] || fail "the container exited"
  sleep 1
done
[[ -n "$health" ]] || fail "/health never answered"
echo "health: $health"
[[ "$health" == *'"status":"ok"'* ]] || fail "unexpected /health response"
if [[ -n "$expected" ]]; then
  [[ "$health" == *"\"version\":\"$expected\""* ]] || fail "expected version $expected"
fi

page="$(curl -fsS "$base/")" || fail "the home page didn't load"
[[ "$page" == *"blazor.webassembly"* ]] || fail "the home page doesn't load the app"
# Client-side routes fall back to the app too.
curl -fsS -o /dev/null "$base/room/ABCD" || fail "/room/ABCD didn't fall back to the app"

assets="$(grep -oE '(src|href)="[^"#]+\.(js|css)"' <<<"$page" | sed -E 's/^(src|href)="//; s/"$//' | grep -v '^https\?://' | sort -u)"
[[ -n "$assets" ]] || fail "found no scripts or stylesheets on the page"
while read -r asset; do
  curl -fsS -o /dev/null "$base/${asset#/}" || fail "$asset is missing"
  echo "ok: $asset"
done <<<"$assets"

echo "smoke test passed"
