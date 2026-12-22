#!/usr/bin/env bash
# Makes a .dmg:  packaging/macos/build.sh <version> <arm64|x64> <published folder> <output folder>
#
# The app is signed ad hoc, not with an Apple developer certificate, so macOS asks the player to allow it once.
set -euo pipefail
version="$1"; arch="$2"; app="$3"; mkdir -p "$4"; out="$(cd "$4" && pwd)"
root="$(cd "$(dirname "$0")/../.." && pwd)"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
bundle="$work/dmg/Indo Wild Water.app"
mkdir -p "$bundle/Contents/MacOS" "$bundle/Contents/Resources"
cp -R "$app/." "$bundle/Contents/MacOS/"
mv "$bundle/Contents/MacOS/assets" "$bundle/Contents/Resources/assets"
chmod 755 "$bundle/Contents/MacOS/IndoWildWater"

set="$work/icon.iconset"; mkdir "$set"
for size in 16 32 128 256 512; do
  sips -z $size $size "$root/assets/art/icon.png" --out "$set/icon_${size}x${size}.png" > /dev/null
  sips -z $((size * 2)) $((size * 2)) "$root/assets/art/icon.png" --out "$set/icon_${size}x${size}@2x.png" > /dev/null
done
iconutil -c icns "$set" -o "$bundle/Contents/Resources/icon.icns"

cat > "$bundle/Contents/Info.plist" <<END
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>Indo Wild Water</string>
  <key>CFBundleDisplayName</key><string>Indo Wild Water</string>
  <key>CFBundleIdentifier</key><string>com.syubadubin.indowildwater</string>
  <key>CFBundleVersion</key><string>$version</string>
  <key>CFBundleShortVersionString</key><string>$version</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleExecutable</key><string>IndoWildWater</string>
  <key>CFBundleIconFile</key><string>icon</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>LSApplicationCategoryType</key><string>public.app-category.sports-games</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSHumanReadableCopyright</key><string>Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios</string>
</dict></plist>
END

codesign --force --deep --sign - "$bundle"
codesign --verify --deep "$bundle"
ln -s /Applications "$work/dmg/Applications"
hdiutil create -volname "Indo Wild Water" -srcfolder "$work/dmg" -ov -format UDZO "$out/IndoWildWater-$version-macos-$arch.dmg"
