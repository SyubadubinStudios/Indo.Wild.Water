#!/usr/bin/env bash
# Makes a .deb and an AppImage:  packaging/linux/build.sh <version> <published folder> <output folder>
set -euo pipefail
version="$1"; app="$(realpath "$2")"; mkdir -p "$3"; out="$(realpath "$3")"
root="$(cd "$(dirname "$0")/../.." && pwd)"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
icon="$work/icon.png"
python3 - "$root/assets/art/icon.png" "$icon" <<'PY'
import sys
from PIL import Image
Image.open(sys.argv[1]).convert("RGBA").resize((512, 512), Image.LANCZOS).save(sys.argv[2])
PY
desktop() {
  cat <<END
[Desktop Entry]
Type=Application
Name=Indo Wild Water
Comment=Surfing, rafting and kayaking across Indonesia
Comment[id]=Selancar, arung jeram, dan kayak di seluruh Indonesia
Exec=$1
Icon=indo-wild-water
Categories=Game;SportsGame;
Terminal=false
END
}

# ---- .deb
deb="$work/deb"
mkdir -p "$deb/DEBIAN" "$deb/opt/indo-wild-water" "$deb/usr/bin" "$deb/usr/share/applications" "$deb/usr/share/icons/hicolor/512x512/apps" "$deb/usr/share/doc/indo-wild-water"
cp -a "$app/." "$deb/opt/indo-wild-water/"
find "$deb/opt" -type f -exec chmod 644 {} +; find "$deb/opt" -type d -exec chmod 755 {} +
chmod 755 "$deb/opt/indo-wild-water/IndoWildWater"
ln -s /opt/indo-wild-water/IndoWildWater "$deb/usr/bin/indo-wild-water"
desktop indo-wild-water > "$deb/usr/share/applications/indo-wild-water.desktop"
cp "$icon" "$deb/usr/share/icons/hicolor/512x512/apps/indo-wild-water.png"
cp "$root/LICENSE" "$deb/usr/share/doc/indo-wild-water/copyright"
cat > "$deb/DEBIAN/control" <<END
Package: indo-wild-water
Version: $version
Architecture: amd64
Section: games
Priority: optional
Maintainer: Syubadubin Studios <noreply@github.com>
Homepage: https://github.com/SyubadubinStudios/Indo.Wild.Water
Installed-Size: $(du -sk "$deb/opt" | cut -f1)
Depends: libc6 (>= 2.39), libstdc++6, libx11-6, libice6, libsm6, libfontconfig1, libudev1, libasound2 | libasound2t64, libvulkan1
Recommends: mesa-vulkan-drivers
Description: Surfing, rafting and kayaking across Indonesia
 A 3D water sports game: barrels at Uluwatu, rapids on the Asahan, crocodile water on the Mamberamo.
 .
 Dibuat oleh Ariana Mischa Fadhila dan Raihanna Feyza Jasmine dari Syubadubin Studios
END
dpkg-deb --root-owner-group --build "$deb" "$out/IndoWildWater-$version-linux-x64.deb"

# ---- AppImage, for every other distribution
dir="$work/IndoWildWater.AppDir"
mkdir -p "$dir/usr/lib/indo-wild-water"
cp -a "$app/." "$dir/usr/lib/indo-wild-water/"; chmod 755 "$dir/usr/lib/indo-wild-water/IndoWildWater"
desktop IndoWildWater > "$dir/indo-wild-water.desktop"
cp "$icon" "$dir/indo-wild-water.png"
printf '#!/bin/sh\nexec "$(dirname "$(readlink -f "$0")")/usr/lib/indo-wild-water/IndoWildWater" "$@"\n' > "$dir/AppRun"; chmod 755 "$dir/AppRun"
curl -fsSL -o "$work/appimagetool" https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage
chmod +x "$work/appimagetool"
ARCH=x86_64 "$work/appimagetool" --appimage-extract-and-run "$dir" "$out/IndoWildWater-$version-linux-x64.AppImage"
