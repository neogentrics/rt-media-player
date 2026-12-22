#!/usr/bin/env bash
# Makes the Linux or Mac download, then starts what it made to prove it opens.
#   scripts/pack-unix.sh <version> <output folder>
# VLC is not shipped in either: Linux uses the distribution's, a Mac uses VLC.app.
set -euo pipefail

version=$1
mkdir -p "$2"
out=$(cd "$2" && pwd)
work=$(mktemp -d)
publish() {
  dotnet publish src/ReconMediaPlayer.App/ReconMediaPlayer.App.csproj --configuration Release --runtime "$1" --self-contained -o "$2"
  printf '%s\n' "$version" > "$2/release-copy.txt"
}
# A player with no VLC, or with a file missing, is gone within seconds.
stays_open() {
  "$@" & local pid=$!
  sleep 20
  if ! kill -0 "$pid" 2>/dev/null; then echo "::error::It closed by itself"; exit 1; fi
  kill "$pid"; wait "$pid" 2>/dev/null || true
  echo "It opened and stayed open."
}

case "$(uname -s)" in
Linux)
  folder="$work/RTMediaPlayer-$version-linux-x64"
  publish linux-x64 "$folder"
  archive="$out/RTMediaPlayer-$version-linux-x64.tar.gz"
  tar -C "$work" -czf "$archive" "$(basename "$folder")"
  mkdir "$work/try"
  tar -C "$work/try" -xzf "$archive"
  stays_open "$work/try/$(basename "$folder")/RTMediaPlayer"
  ;;
Darwin)
  # The Mac it runs on decides which Mac it is for: Apple silicon (arm64) or Intel (x86_64).
  case "$(uname -m)" in
    arm64) rid=osx-arm64; label=macos-arm64 ;;
    x86_64) rid=osx-x64; label=macos-x64 ;;
    *) echo "::error::An unknown Mac: $(uname -m)"; exit 1 ;;
  esac
  app="$work/RT Media Player.app"
  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  publish "$rid" "$app/Contents/Resources/app"

  cat > "$app/Contents/MacOS/launcher" <<'LAUNCH'
#!/bin/bash
here="$(cd "$(dirname "$0")/.." && pwd)"
for vlc in "/Applications/VLC.app" "$HOME/Applications/VLC.app"; do
  if [ -d "$vlc/Contents/MacOS/lib" ]; then
    export RMP_LIBVLC_DIR="$vlc/Contents/MacOS/lib"
    export VLC_PLUGIN_PATH="$vlc/Contents/MacOS/plugins"
    exec "$here/Resources/app/RTMediaPlayer" "$@"
  fi
done
osascript -e 'display alert "RT Media Player needs VLC" message "Install VLC from videolan.org into Applications, then open RT Media Player again."'
LAUNCH
  chmod +x "$app/Contents/MacOS/launcher"

  icons="$work/icon.iconset"
  mkdir "$icons"
  for size in 16 32 128 256 512; do
    sips -z $size $size build/icon.png --out "$icons/icon_${size}x${size}.png" > /dev/null
    sips -z $((size * 2)) $((size * 2)) build/icon.png --out "$icons/icon_${size}x${size}@2x.png" > /dev/null
  done
  iconutil -c icns "$icons" -o "$app/Contents/Resources/icon.icns"

  cat > "$app/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleName</key><string>RT Media Player</string>
  <key>CFBundleIdentifier</key><string>com.recontowers.mediaplayer</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleExecutable</key><string>launcher</string>
  <key>CFBundleIconFile</key><string>icon</string>
  <key>CFBundleShortVersionString</key><string>${version%%-*}</string>
  <key>CFBundleVersion</key><string>${version%%-*}</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST

  # Not notarised. An Apple silicon Mac still refuses code with no signature at all (an Intel one is
  # happy with it, but the same steps are harmless there).
  find "$app/Contents/Resources/app" -type f \( -name '*.dylib' -o -name RTMediaPlayer -o -name createdump \) -exec codesign --force --sign - {} \;
  codesign --force --sign - "$app"
  codesign --verify "$app"

  archive="$out/RTMediaPlayer-$version-$label.zip"
  ditto -c -k --keepParent "$app" "$archive"
  mkdir "$work/try"
  ditto -x -k "$archive" "$work/try"
  stays_open "$work/try/RT Media Player.app/Contents/MacOS/launcher"
  ;;
*) echo "Linux or macOS only"; exit 1 ;;
esac
