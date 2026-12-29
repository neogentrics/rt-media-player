#!/usr/bin/env bash
# Makes a small home-made DVD folder with menus, for trying DVD menus. Needs ffmpeg, dvdauthor and
# spumux (in the dvdauthor package) and ImageMagick: tools for making test files only, none shipped.
#
# What the disc does:
#   put in     a short yellow opening video, then the title menu
#   title menu (magenta, a still) "Play" plays the film, "Scenes" opens the scene menu
#   scene menu (cyan, goes round and round) scene 1, scene 2, back to the title menu
#   the film   red for 6 seconds, then green for 6, then back to the title menu
#
# The tests keep a copy of its VIDEO_TS (without the .BUP files) so that they need none of these tools.
#
#   scripts/make-test-menu-dvd.sh <folder to hold VIDEO_TS>
set -euo pipefail
out=$(mkdir -p "$1" && cd "$1" && pwd)
work=$(mktemp -d)
cd "$work"
im=$(command -v magick || command -v convert)

video() { # name colour seconds tone [boxes]
  ffmpeg -loglevel error -y -f lavfi -i "color=c=$2:s=720x480:r=30000/1001:d=$3" \
    -f lavfi -i "sine=frequency=$4:sample_rate=48000:d=$3" ${5:+-vf "$5"} \
    -map 0:v -map 1:a -target ntsc-dvd -b:v 1M -b:a 96k "$1.mpg"
}

# Button places, in the picture's own pixels.
box1="100 300 300 360"
box2="420 300 620 360"
box3="260 400 460 450"

boxes() { # "x0 y0 x1 y1"... as white frames drawn into the picture itself
  local list=() b x0 y0 x1 y1
  for b in "$@"; do
    read -r x0 y0 x1 y1 <<<"$b"
    list+=("drawbox=x=$x0:y=$y0:w=$((x1 - x0)):h=$((y1 - y0)):color=white:t=4")
  done
  (IFS=,; echo "${list[*]}")
}

# A picture that is clear everywhere but the buttons, in one flat colour.
layer() { # file colour "x0 y0 x1 y1"...
  local file=$1 colour=$2 draw=() b x0 y0 x1 y1
  shift 2
  for b in "$@"; do
    read -r x0 y0 x1 y1 <<<"$b"
    draw+=(-draw "rectangle $((x0 + 10)),$((y0 + 10)) $((x1 - 10)),$((y1 - 10))")
  done
  "$im" -size 720x480 xc:none +antialias -fill "$colour" "${draw[@]}" -type PaletteAlpha "PNG8:$file"
}

subtitled() { # menu buttons-xml "boxes..."
  local name=$1 buttons=$2
  shift 2
  layer "$name-over.png" '#ffff00' "$@"
  layer "$name-press.png" '#000000' "$@"
  cat >"$name.xml" <<XML
<subpictures><stream>
  <spu start="00:00:00.00" force="yes" highlight="$name-over.png" select="$name-press.png">
$buttons
  </spu>
</stream></subpictures>
XML
  VIDEO_FORMAT=NTSC spumux -m dvd -s 0 "$name.xml" <"$name.mpg" >"$name-menu.mpg" 2>"$name.log" || { cat "$name.log" >&2; exit 1; }
}

button() { # name "x0 y0 x1 y1" up down left right
  read -r x0 y0 x1 y1 <<<"$2"
  echo "    <button name=\"$1\" x0=\"$x0\" y0=\"$y0\" x1=\"$x1\" y1=\"$y1\" up=\"$3\" down=\"$4\" left=\"$5\" right=\"$6\" />"
}

video intro yellow 2 300
video red red 6 440
video green green "${RMP_TEST_SCENE_SECONDS:-6}" 550
video title magenta 1 700 "$(boxes "$box1" "$box2")"
video scenes cyan 2 880 "$(boxes "$box1" "$box2" "$box3")"

subtitled title "$(button 1 "$box1" 1 1 2 2)
$(button 2 "$box2" 2 2 1 1)" "$box1" "$box2"
subtitled scenes "$(button 1 "$box1" 3 3 2 2)
$(button 2 "$box2" 3 3 1 1)
$(button 3 "$box3" 1 1 3 3)" "$box1" "$box2" "$box3"

cat >disc.xml <<XML
<dvdauthor>
  <vmgm>
    <fpc>jump title 1;</fpc>
    <menus>
      <video format="ntsc" />
      <pgc entry="title">
        <button>jump title 2;</button>
        <button>jump titleset 2 menu entry root;</button>
        <vob file="title-menu.mpg" pause="inf" />
      </pgc>
    </menus>
  </vmgm>
  <titleset>
    <titles>
      <pgc><vob file="intro.mpg" /><post>call vmgm menu 1;</post></pgc>
    </titles>
  </titleset>
  <titleset>
    <menus>
      <pgc entry="root">
        <button>jump title 1 chapter 1;</button>
        <button>jump title 1 chapter 2;</button>
        <button>jump vmgm menu 1;</button>
        <vob file="scenes-menu.mpg" />
        <post>jump pgc 1;</post>
      </pgc>
    </menus>
    <titles>
      <audio lang="en" />
      <pgc><vob file="red.mpg" chapters="0" /><vob file="green.mpg" chapters="0" /><post>call vmgm menu 1;</post></pgc>
    </titles>
  </titleset>
</dvdauthor>
XML
VIDEO_FORMAT=NTSC dvdauthor -o "$out" -x disc.xml >dvdauthor.log 2>&1 || { cat dvdauthor.log >&2; exit 1; }
cd /
rm -r "$work"
