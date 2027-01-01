#!/bin/sh
set -eu

cd "$(dirname "$0")/.."
dest="$(dirname "$PWD")/Main"
app="$dest/Alpenglow Season.app"
mkdir -p "$dest" Logs

# Cheetah 0.58 cannot link against the 27.0 SDK's new architectures.
# Keep an explicit SDKROOT and other Xcode versions untouched.
compat=/Library/Developer/CommandLineTools/SDKs/MacOSX26.5.sdk
if [ -z "${SDKROOT:-}" ] && [ -d "$compat" ] && [ "$(xcrun --show-sdk-version)" = 27.0 ]; then
    export SDKROOT="$compat"
fi

# Regenerate the match before Unity compiles the player bindings.
unity run "$PWD" --no-tail --timeout 600 --log-file "$PWD/Logs/ski-match.log" \
    -- -nographics -executeMethod PurrNet.Cheetah.Editor.PurrBuild.Batch

# Keep the CLI's build record outside Unity's signed .app directory.
unity build "$PWD" --target StandaloneOSX --output "$app" \
    --provenance-path "$dest/Alpenglow Season.provenance.json" \
    --log-file "$PWD/Logs/season-mac.log" --no-tail --timeout 1200
codesign --verify --deep --strict --verbose=2 "$app"
