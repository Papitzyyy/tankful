#!/bin/bash
# Tankful for Mac installer:  curl -fsSL https://tankful.tech/install.sh | bash
set -euo pipefail
URL="https://github.com/Papitzyyy/tankful/releases/latest/download/Tankful-mac.zip"
DEST="/Applications"; [ -w "$DEST" ] || DEST="$HOME/Applications"
mkdir -p "$DEST"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
echo "Downloading Tankful..."
curl -fsSL "$URL" -o "$TMP/Tankful.zip"
ditto -x -k "$TMP/Tankful.zip" "$TMP"
pkill -x Tankful 2>/dev/null || true
rm -rf "$DEST/Tankful.app"
mv "$TMP/Tankful.app" "$DEST/"
xattr -dr com.apple.quarantine "$DEST/Tankful.app" 2>/dev/null || true
found=0
for a in claude codex agy; do command -v $a >/dev/null 2>&1 && found=1; done
[ $found = 0 ] && echo "Heads-up: Claude Code, Codex or Antigravity wasn't found. Tankful shows their limits once one is installed and signed in."
open "$DEST/Tankful.app"
echo "Tankful is installed in $DEST and running. Look at the top of your screen."
