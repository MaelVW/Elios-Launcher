#!/bin/bash
# Baut die Mac-App «Elios Launcher.app» (Fenster, darin auch die Kommandozeile elios)
# für Apple Silicon (arm64) und Intel (x64): dist/Elios-<version>-macos-<arch>.zip
# Läuft nur auf einem Mac (sips, iconutil, codesign, ditto), z.B. im GitHub-Build.
# Die App ist nicht von Apple beglaubigt, nur ad hoc signiert (siehe README: erster Start).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
ver=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$root/Directory.Build.props")
dist="$root/dist"
mkdir -p "$dist"

# Icon: icns aus dem Engel (512 px)
iconset="$dist/elios.iconset"
rm -rf "$iconset"; mkdir -p "$iconset"
src="$root/docs/bilder/icon.png"
for s in 16 32 64 128 256 512; do
  sips -z $s $s "$src" --out "$iconset/icon_${s}x${s}.png" >/dev/null
done
for s in 16 32 128 256; do cp "$iconset/icon_$((s*2))x$((s*2)).png" "$iconset/icon_${s}x${s}@2x.png"; done
rm -f "$iconset/icon_64x64.png"
iconutil -c icns "$iconset" -o "$dist/elios.icns"

for arch in arm64 x64; do
  work="$dist/mac-$arch"
  app="$work/Elios Launcher.app"
  rm -rf "$work"; mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  for p in Elios.Desktop Elios.Cli; do
    dotnet publish "$root/src/$p" -c Release -r "osx-$arch" --self-contained true -o "$app/Contents/MacOS" --nologo -v q
  done
  rm -f "$app/Contents/MacOS/"*.pdb
  cp "$dist/elios.icns" "$app/Contents/Resources/elios.icns"
  cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>Elios Launcher</string>
  <key>CFBundleDisplayName</key><string>Elios Launcher</string>
  <key>CFBundleIdentifier</key><string>com.xiruprojekts.elios</string>
  <key>CFBundleExecutable</key><string>EliosLauncher</string>
  <key>CFBundleIconFile</key><string>elios.icns</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>$ver</string>
  <key>CFBundleVersion</key><string>$ver</string>
  <key>LSMinimumSystemVersion</key><string>12.0</string>
  <key>LSApplicationCategoryType</key><string>public.app-category.games</string>
  <key>NSHighResolutionCapable</key><true/>
  <key>NSHumanReadableCopyright</key><string>© 2026 Xiruprojekts</string>
</dict>
</plist>
PLIST
  chmod +x "$app/Contents/MacOS/EliosLauncher" "$app/Contents/MacOS/elios"
  # Ad-hoc-Signatur: ohne sie startet Apple Silicon die App gar nicht.
  codesign --force --deep --sign - "$app"
  (cd "$work" && ditto -c -k --keepParent "Elios Launcher.app" "$dist/Elios-$ver-macos-$arch.zip")
  echo "fertig: dist/Elios-$ver-macos-$arch.zip"
done
