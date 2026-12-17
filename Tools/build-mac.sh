#!/bin/sh
set -eu

cd "$(dirname "$0")/.."
dest="$(dirname "$PWD")/Main"
app="$dest/Alpenglow Season.app"
mkdir -p "$dest" Logs

# Keep the CLI's build record outside Unity's signed .app directory.
unity build "$PWD" --target StandaloneOSX --output "$app" \
    --provenance-path "$dest/Alpenglow Season.provenance.json" \
    --log-file "$PWD/Logs/season-mac.log" --no-tail --timeout 1200
codesign --verify --deep --strict --verbose=2 "$app"
