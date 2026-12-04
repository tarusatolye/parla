#!/usr/bin/env bash
# Builds Parla.app (macOS menu bar app) into ./dist-mac
# Usage: ./build-mac.sh [--sign "Developer ID Application: ..."]
set -euo pipefail

ROOT="$(cd "$(dirname "$0")" && pwd)"
OUT="$ROOT/dist-mac"
APP="$OUT/Parla.app"
VERSION="0.2.0"
SIGN_ID="-"
[[ "${1:-}" == "--sign" && -n "${2:-}" ]] && SIGN_ID="$2"

echo "[1/4] Compiling (release)..."
(cd "$ROOT/mac" && swift build -c release --arch arm64 --arch x86_64 2>/dev/null || swift build -c release)
BIN="$(cd "$ROOT/mac" && swift build -c release --show-bin-path)/Parla"

echo "[2/4] Assembling bundle..."
rm -rf "$APP"; mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN" "$APP/Contents/MacOS/Parla"

echo "[3/4] Copying icon..."
cp "$ROOT/assets/icon/Parla.icns" "$APP/Contents/Resources/Parla.icns"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleIdentifier</key><string>tr.tarus.parla</string>
  <key>CFBundleName</key><string>Parla</string>
  <key>CFBundleDisplayName</key><string>Parla</string>
  <key>CFBundleExecutable</key><string>Parla</string>
  <key>CFBundleIconFile</key><string>Parla</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$VERSION</string>
  <key>CFBundleVersion</key><string>$VERSION</string>
  <key>LSMinimumSystemVersion</key><string>13.0</string>
  <key>LSUIElement</key><true/>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST

echo "[4/4] Signing ($SIGN_ID)..."
codesign --force --deep --options runtime --sign "$SIGN_ID" "$APP"
echo "Build succeeded: $APP"
