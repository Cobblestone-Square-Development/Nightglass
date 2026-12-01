#!/usr/bin/env bash
# Rebuild the bundled three.js the role models use: src/Nightglass.Web/wwwroot/lib/three/three-models.js.
# Only the parts of three.js the page uses are kept, minified into one ES module, so it's served from our own
# origin (the CSP allows no other script sources). Needs Node/npm; nothing is added to the repo except the output.
#   scripts/vendor-three.sh
set -euo pipefail
THREE_VERSION=0.187.0
ESBUILD_VERSION=0.28.2

root="$(cd "$(dirname "$0")/.." && pwd)"
out="$root/src/Nightglass.Web/wwwroot/lib/three"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

cd "$work"
npm init -y >/dev/null
npm install --silent --ignore-scripts --no-audit --no-fund "three@$THREE_VERSION" "esbuild@$ESBUILD_VERSION"
# esbuild ships its binary as an optional dependency; it needs its install script to pick the platform binary.
node node_modules/esbuild/install.js

cat > entry.js <<'JS'
export {
  WebGLRenderer, Scene, PerspectiveCamera, HemisphereLight, DirectionalLight, AnimationMixer, LoopRepeat,
  Color, NeutralToneMapping, SRGBColorSpace, Box3, Vector3, Timer,
} from 'three';
export { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
JS

mkdir -p "$out"
node_modules/.bin/esbuild entry.js --bundle --minify --format=esm --target=es2020 --legal-comments=none \
  --outfile="$out/three-models.js"
cp node_modules/three/LICENSE "$out/LICENSE"
{
  echo "// three.js ${THREE_VERSION} (MIT, see LICENSE), bundled by scripts/vendor-three.sh"
  cat "$out/three-models.js"
} > "$out/three-models.js.tmp" && mv "$out/three-models.js.tmp" "$out/three-models.js"
ls -l "$out"
