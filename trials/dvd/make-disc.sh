#!/usr/bin/env bash
# Makes a small home-made DVD folder and disc image for trying DVD playing. Needs ffmpeg,
# dvdauthor and genisoimage (tools for making test files only; none of them is shipped).
# The main video is three separately made parts (red, green, blue), so the stream's clock starts
# again at each join; a short yellow video comes first, so "the longest" has to be worked out.
set -euo pipefail
out=$(mkdir -p "$1" && cd "$1" && pwd)
work=$(mktemp -d)

part() { # name colour seconds tone
  ffmpeg -loglevel error -y -f lavfi -i "color=c=$2:s=720x480:r=30000/1001:d=$3" \
    -f lavfi -i "sine=frequency=$4:sample_rate=48000:d=$3" -f lavfi -i "sine=frequency=$(($4 * 2)):sample_rate=48000:d=$3" \
    -map 0:v -map 1:a -map 2:a -target ntsc-dvd -b:v 3M "$work/$1.mpg"
}
part intro yellow 3 300
part red red 6 440
part green green 6 550
part blue blue 6 660

cat > "$work/disc.xml" <<XML
<dvdauthor>
  <vmgm />
  <titleset>
    <titles>
      <audio lang="en" /><audio lang="fr" />
      <pgc><vob file="$work/intro.mpg" /></pgc>
    </titles>
  </titleset>
  <titleset>
    <titles>
      <audio lang="en" /><audio lang="fr" />
      <pgc><vob file="$work/red.mpg" chapters="0,3" /><vob file="$work/green.mpg" chapters="0" /><vob file="$work/blue.mpg" chapters="0" /></pgc>
    </titles>
  </titleset>
</dvdauthor>
XML
VIDEO_FORMAT=NTSC dvdauthor -o "$out/disc" -x "$work/disc.xml"
genisoimage -quiet -dvd-video -V HOME_MADE_DVD -o "$out/disc.iso" "$out/disc"
rm -r "$work"
ls -l "$out/disc/VIDEO_TS" "$out/disc.iso"
