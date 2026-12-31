#!/bin/bash
# macos/build/KeypadOverlay.app 을 만든다.
set -euo pipefail
cd "$(dirname "$0")/.."
swift build -c release
APP=build/KeypadOverlay.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$(swift build -c release --show-bin-path)/KeypadOverlay" "$APP/Contents/MacOS/"
cp Resources/Info.plist "$APP/Contents/"
cp ../assets/KeypadOverlay.icns "$APP/Contents/Resources/"
codesign -s - --force "$APP"
codesign -v "$APP"
echo "만듦: macos/$APP"
