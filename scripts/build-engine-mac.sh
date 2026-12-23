#!/usr/bin/env bash
# Takes the player engine for a Mac from VideoLAN's own VLC.app, keeping only the parts on our
# list, so nobody has to install VLC.
#   scripts/build-engine-mac.sh <output folder>
# The result is <output>/lib and <output>/plugins, with <output>/licenses. See docs/player-engine.md.
#
# The version is pinned on purpose. In VLC's own build recipe for it (contrib/src/ffmpeg/rules.mak)
# FFmpeg is never given --enable-gpl, and the GPL libraries (libpostproc, x264, x265, liba52,
# libmad, faad2 and the rest marked REQUIRE_GPL) each sit in a plug-in of their own that the list
# doesn't name. Check both again before moving to another version.
set -euo pipefail

version=3.0.24
root="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$1"
out=$(cd "$1" && pwd)

case "$(uname -m)" in
  arm64) arch=arm64;   sha=64a89d93cdd30b0e97131743e246373db82d6826ea882d265d46d74b136da2b7 ;;
  *)     arch=intel64; sha=1ef6c903e2dc026d4e58ddf7b2a9ed0eb6f8caf80a9a9f46f96490340b962707 ;;
esac
temp=$(mktemp -d)
curl -fsSL -o "$temp/vlc.dmg" "https://download.videolan.org/pub/videolan/vlc/$version/macosx/vlc-$version-$arch.dmg"
echo "$sha  $temp/vlc.dmg" | shasum -a 256 -c - > /dev/null || { echo "::error::The VLC download is not the file expected"; exit 1; }
hdiutil attach -quiet -nobrowse -readonly -mountpoint "$temp/disk" "$temp/vlc.dmg"
trap 'hdiutil detach -quiet "$temp/disk" || true' EXIT
from="$temp/disk/VLC.app/Contents/MacOS"
echo "Engine from VLC $version ($arch)"

rm -rf "$out/lib" "$out/plugins" "$out/licenses"
mkdir -p "$out/lib" "$out/plugins" "$out/licenses"
# One file each, under the plain names LibVLCSharp asks for: an update package can't be trusted with links.
cp -L "$from/lib/libvlc.dylib" "$out/lib/libvlc.dylib"
cp -L "$from/lib/libvlccore.dylib" "$out/lib/libvlccore.dylib"

marker="GNU General Public License, version"
while IFS= read -r name; do
  case "$name" in ''|'#'*) continue ;; esac
  file="$from/plugins/lib${name}_plugin.dylib"
  [ -f "$file" ] || continue
  if grep -qF "$marker" "$file"; then echo "Left out, GPL: $name"; continue; fi
  cp "$file" "$out/plugins/"
done < "$root/build/engine-mac-plugins.txt"

echo "Not taken:"
for file in "$from"/plugins/*.dylib; do
  [ -f "$out/plugins/$(basename "$file")" ] || basename "$file" _plugin.dylib | sed 's/^lib//'
done | tr '\n' ' '
echo

bad=$(grep -rlE "$marker|libavcodec license: GPL|libavutil license: GPL|libpostproc license:" "$out" || true)
[ -z "$bad" ] || { echo "::error::GPL code in: $bad"; exit 1; }
for needed in mp4 mkv ts ogg avcodec subsdec libass freetype auhal vmem filesystem; do
  [ -f "$out/plugins/lib${needed}_plugin.dylib" ] || { echo "::error::No $needed plug-in"; exit 1; }
done

# Point everything at those plain names, then sign again (a changed file loses its signature).
for file in "$out"/lib/*.dylib "$out"/plugins/*.dylib; do
  chmod u+w "$file"
  case "$file" in "$out"/lib/*) install_name_tool -id "@rpath/$(basename "$file")" "$file" ;; esac
  for ref in $(otool -L "$file" | awk 'NR>1 {print $1}' | grep -E '/lib(vlc|vlccore)\.[0-9]+\.dylib$' || true); do
    install_name_tool -change "$ref" "${ref%.*.dylib}.dylib" "$file"
  done
  codesign --force --sign - "$file" 2>/dev/null
done

# Nothing may point at a file that stays behind in VLC.app.
while IFS= read -r file; do
  for needed in $(otool -L "$file" | awk 'NR>1 {print $1}' | grep -E "^@(rpath|loader_path|executable_path)/" || true); do
    [ -f "$out/lib/$(basename "$needed")" ] || [ "$(basename "$needed")" = "$(basename "$file")" ] \
      || { echo "::error::$(basename "$file") needs $needed, which was not taken"; exit 1; }
  done
done < <(find "$out" -name '*.dylib')

cp "$root/licenses/LGPL-2.1.txt" "$out/licenses/VLC-and-FFmpeg-LGPL-2.1.txt"
rm -f "$temp/vlc.dmg"
du -sh "$out"
ls "$out/plugins" | wc -l
