#!/bin/bash
# Builds Tankful.app (Apple Silicon + Intel) and Tankful-mac.zip. Run on a Mac with Xcode tools.
set -euo pipefail
cd "$(dirname "$0")"
rm -rf build && mkdir -p build/Tankful.app/Contents/{MacOS,Resources}
for arch in arm64 x86_64; do
  swiftc -O -target $arch-apple-macos13.0 -o build/Tankful-$arch main.swift Readers.swift
done
lipo -create build/Tankful-arm64 build/Tankful-x86_64 -output build/Tankful.app/Contents/MacOS/Tankful
cp Info.plist build/Tankful.app/Contents/
cp ../claude.png ../antigravity.png ../PapiCodex.png build/Tankful.app/Contents/Resources/
# App icon from the same tank logo as Windows
mkdir -p build/Tankful.iconset
for s in 16 32 128 256 512; do
  sips -z $s $s ../PapimeterAI.png --out build/Tankful.iconset/icon_${s}x${s}.png >/dev/null
  d=$((s*2)); sips -z $d $d ../PapimeterAI.png --out build/Tankful.iconset/icon_${s}x${s}@2x.png >/dev/null
done
iconutil -c icns build/Tankful.iconset -o build/Tankful.app/Contents/Resources/Tankful.icns
codesign --force --deep -s - build/Tankful.app
(cd build && ditto -c -k --keepParent Tankful.app Tankful-mac.zip)
echo "Built mac/build/Tankful-mac.zip"
