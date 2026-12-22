#!/usr/bin/env bash
# Makes the Linux or Mac installer and its update feed with Velopack, on the system it is for.
#   scripts/pack-unix.sh <version> <output folder> [release notes file]
#   Linux: RTMediaPlayer-<version>-linux-x64.AppImage
#   Mac:   RTMediaPlayer-<version>-macos-<arm64|x64>.pkg and the same app as a .zip
# Beside them, the update package and releases.<channel>.json, which installed copies read.
# VLC is not shipped in either: Linux uses the distribution's, a Mac uses VLC.app.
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
  # entitlements let .NET run its code and load VLC, which someone else signed.
  pack+=(--icon "$work/icon.icns" --bundleId com.recontowers.mediaplayer
         --signAppIdentity - --signEntitlements build/mac-entitlements.plist)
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
