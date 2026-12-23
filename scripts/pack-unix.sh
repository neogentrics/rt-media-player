#!/usr/bin/env bash
# Makes the Linux or Mac installer and its update feed with Velopack, on the system it is for.
#   scripts/pack-unix.sh <version> <output folder> [release notes file]
#   Linux: RTMediaPlayer-<version>-linux-x64.AppImage, .tar.gz, and rt-media-player .deb and .rpm
#   Mac:   RTMediaPlayer-<version>-macos-<arm64|x64>.pkg and the same app as a .zip
# Beside them, the update package and releases.<channel>.json, which installed copies read.
# Both carry their own player engine, so nobody has to install VLC:
#   Linux: ENGINE_DIR names a folder made by scripts/build-engine-linux.sh.
#   Mac:   it is taken from the VLC.app on this computer by scripts/build-engine-mac.sh.
# Needs: dotnet tool install --global vpk --version 1.2.161
set -euo pipefail

version=$1
mkdir -p "$2"
out=$(cd "$2" && pwd)
notes=${3:-}
[ -z "$notes" ] || notes="$(cd "$(dirname "$notes")" && pwd)/$(basename "$notes")"
cd "$(dirname "$0")/.."
work=$(mktemp -d)
feed="$work/feed"
id=ReconTowers.RTMediaPlayer

case "$(uname -s) $(uname -m)" in
  "Linux x86_64") rid=linux-x64; channel=linux; label=linux-x64 ;;
  "Darwin arm64") rid=osx-arm64; channel=osx-arm64; label=macos-arm64 ;;
  "Darwin x86_64") rid=osx-x64; channel=osx-x64; label=macos-x64 ;;
  *) echo "::error::Linux (64-bit) or macOS only, not $(uname -s) $(uname -m)"; exit 1 ;;
esac

dotnet publish src/ReconMediaPlayer.App/ReconMediaPlayer.App.csproj --configuration Release --runtime "$rid" --self-contained -o "$work/app"

# The engine goes in vlc/ beside the program, where the app looks for it.
if [ "$rid" = linux-x64 ]; then
  [ -n "${ENGINE_DIR:-}" ] && [ -d "$ENGINE_DIR/lib" ] || { echo "::error::ENGINE_DIR must name a built engine"; exit 1; }
  engine=$ENGINE_DIR
else
  engine="$work/engine"
  bash scripts/build-engine-mac.sh "$engine"
fi
mkdir -p "$work/app/vlc" "$work/app/licenses/engine"
cp -R "$engine/lib" "$work/app/vlc/lib"
[ ! -d "$engine/plugins" ] || cp -R "$engine/plugins" "$work/app/vlc/plugins"
cp "$engine"/licenses/* "$work/app/licenses/engine/"

# Before Velopack, which adds its own files: the packages it has no part in.
[ "$rid" != linux-x64 ] || bash scripts/pack-linux-packages.sh "$work/app" "$version" "$out"

pack=(vpk pack --packId "$id" --packVersion "$version" --packDir "$work/app" --mainExe RTMediaPlayer
      --packTitle "RT Media Player" --packAuthors "Recon Towers" --channel "$channel" --outputDir "$feed")
[ -z "$notes" ] || pack+=(--releaseNotes "$notes")

if [ "$rid" = linux-x64 ]; then
  pack+=(--icon build/icon.png --categories "AudioVideo;Player")
else
  icons="$work/icon.iconset"
  mkdir "$icons"
  for size in 16 32 128 256 512; do
    sips -z $size $size build/icon.png --out "$icons/icon_${size}x${size}.png" > /dev/null
    sips -z $((size * 2)) $((size * 2)) build/icon.png --out "$icons/icon_${size}x${size}@2x.png" > /dev/null
  done
  iconutil -c icns "$icons" -o "$work/icon.icns"
  # No Apple developer account yet, so signed with no identity ("-") and not notarised. The
  # entitlements let .NET run its code and load the engine, which someone else signed.
  # macOS 14 is the oldest that .NET 10 runs on, and saying so makes an older Mac refuse politely.
  sed "s/@VERSION@/${version%%-*}/g" build/mac-info.plist > "$work/Info.plist"
  pack+=(--icon "$work/icon.icns" --plist "$work/Info.plist"
         --signAppIdentity - --signEntitlements build/mac.entitlements)
fi
"${pack[@]}"
ls -l "$feed"

# What people download gets the version in its name, like the Windows files. The feed files
# keep Velopack's names, which installed copies look for.
if [ "$rid" = linux-x64 ]; then
  mv "$feed"/*.AppImage "$out/RTMediaPlayer-$version-$label.AppImage"
  chmod +x "$out/RTMediaPlayer-$version-$label.AppImage"
else
  mv "$feed"/*.pkg "$out/RTMediaPlayer-$version-$label.pkg"
  mv "$feed"/*Portable.zip "$out/RTMediaPlayer-$version-$label.zip"
fi
cp "$feed/releases.$channel.json" "$feed"/*-full.nupkg "$out/"
rm -rf "$work"
