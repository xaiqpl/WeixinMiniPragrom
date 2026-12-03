#!/bin/sh
set -eu
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$SCRIPT_DIR"

export NPM_CONFIG_REGISTRY='https://registry.npmjs.org/'
npm ci --registry='https://registry.npmjs.org/' --omit=dev

rm -rf dist
mkdir -p dist
cp -R src dist/src
cp run.sh package.json package-lock.json dist/
cp -R node_modules dist/node_modules
chmod 755 dist/run.sh

echo "[build] dist ready"
