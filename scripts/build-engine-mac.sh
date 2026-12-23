#!/usr/bin/env bash
# Takes the player engine for a Mac from VideoLAN's own VLC.app, keeping only the parts on our
# list and nothing that is GPL, so nobody has to install VLC.
#   scripts/build-engine-mac.sh <output folder> [VLC.app]
# The result is <output>/lib and <output>/plugins, with <output>/licenses. See docs/player-engine.md.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$1"
out=$(cd "$1" && pwd)
app=${2:-/Applications/VLC.app}
from="$app/Contents/MacOS"
[ -d "$from/lib" ] || { echo "::error::No VLC.app to take the engine from at $app"; exit 1; }
echo "Engine from VLC $(defaults read "$app/Contents/Info" CFBundleShortVersionString), $(uname -m)"

rm -rf "$out/lib" "$out/plugins" "$out/licenses"
mkdir -p "$out/lib" "$out/plugins" "$out/licenses"
# One file each, under the name LibVLCSharp and the plug-ins ask for: no links.
cp -L "$from/lib/libvlc.dylib" "$out/lib/libvlc.dylib"
cp -L "$from/lib/libvlccore.dylib" "$out/lib/libvlccore.dylib"
cp -L "$from/lib/libvlc.5.dylib" "$out/lib/libvlc.5.dylib"
cp -L "$from/lib/libvlccore.9.dylib" "$out/lib/libvlccore.9.dylib"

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

bad=$(grep -rlE "$marker|libavcodec license: GPL|libavutil license: GPL|libpostproc license: GPL" "$out" || true)
[ -z "$bad" ] || { echo "::error::GPL code in: $bad"; exit 1; }
grep -q "libavcodec license: LGPL" "$out/plugins/libavcodec_plugin.dylib" || { echo "::error::FFmpeg does not say it is LGPL"; exit 1; }
for needed in mp4 mkv ts ogg avcodec subsdec libass freetype auhal vmem filesystem; do
  [ -f "$out/plugins/lib${needed}_plugin.dylib" ] || { echo "::error::No $needed plug-in"; exit 1; }
done
# Nothing may point at a file that stays behind in VLC.app.
while IFS= read -r file; do
  otool -L "$file" | awk 'NR>1 {print $1}' | grep -E "^@(rpath|loader_path|executable_path)/" | while IFS= read -r needed; do
    [ -f "$out/lib/$(basename "$needed")" ] || [ "$(basename "$needed")" = "$(basename "$file")" ] \
      || { echo "::error::$(basename "$file") needs $needed, which was not taken"; exit 1; }
  done
done < <(find "$out" -name '*.dylib')

cp "$root/licenses/LGPL-2.1.txt" "$out/licenses/VLC-LGPL-2.1.txt"
du -sh "$out"
ls "$out/plugins" | wc -l
