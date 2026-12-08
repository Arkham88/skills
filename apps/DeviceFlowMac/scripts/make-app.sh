#!/bin/bash
# Builds DeviceFlow.app (one file that runs on Apple silicon and Intel Macs) into build/,
# and a .zip of it ready to download.
set -euo pipefail
cd "$(dirname "$0")/.."

swift build -c release --arch arm64 --arch x86_64
BIN="$(swift build -c release --arch arm64 --arch x86_64 --show-bin-path)/DeviceFlowMac"

APP=build/DeviceFlow.app
rm -rf build
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN" "$APP/Contents/MacOS/DeviceFlow"
cp Info.plist "$APP/Contents/Info.plist"
iconutil -c icns Resources/AppIcon.iconset -o "$APP/Contents/Resources/AppIcon.icns"

# Ad-hoc signature: lets the app run on this Mac. For other Macs it still needs Apple's notarization.
codesign --force --deep --sign - "$APP"

ditto -c -k --keepParent "$APP" build/DeviceFlow-macOS.zip
echo "Built $APP and build/DeviceFlow-macOS.zip"
