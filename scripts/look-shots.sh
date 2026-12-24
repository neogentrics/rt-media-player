#!/usr/bin/env bash
# Photographs the player in every look, light and dark, and in some of the other colour families,
# to be looked at. Nothing here passes or fails: a person has to look.
#
#   bash scripts/look-shots.sh <out folder> <command that starts the player...>
#
# Needs: xvfb, openbox, wmctrl, xdotool, imagemagick, ffmpeg.
set -u
out=$(mkdir -p "$1" && cd "$1" && pwd); shift
work=$(mktemp -d)

export DISPLAY=:98
Xvfb :98 -screen 0 1400x900x24 >/dev/null 2>&1 & xvfb=$!
sleep 1
openbox >/dev/null 2>&1 & wm=$!

mkdir "$work/songs" "$work/data" "$work/shots"
for n in 1 2 3; do ffmpeg -v error -f lavfi -i sine=frequency=$((500 + n * 100)) -t 90 -metadata title="Practice song $n" -metadata artist="Test tone" "$work/songs/$n.mp3"; done
export RMP_DATA_DIR="$work/data" XDG_CONFIG_HOME="$work/config"

# take <name> <theme> <mode> <look> [<x> <y> to click, then the window that opens is photographed]
take() {
  local name=$1 theme=$2 mode=$3 look=$4 x=${5:-} y=${6:-} win app front
  rm -rf "$work/data"; mkdir -p "$work/data"
  printf '{"TutorialSkipped":true,"SeenVersion":"9.0.0","Width":1100,"Height":720,"CalmVisuals":false,"Theme":"%s","ThemeMode":"%s","Look":"%s"}' \
    "$theme" "$mode" "$look" > "$work/data/settings.json"
  "${player[@]}" "$work/songs/1.mp3" "$work/songs/2.mp3" "$work/songs/3.mp3" >>"$out/app.log" 2>&1 & app=$!
  win=$(timeout 30 xdotool search --sync --onlyvisible --name "RT Media Player" | head -1); sleep 5
  xdotool windowactivate --sync "$win"; sleep 0.5
  if [ -n "$x" ]; then
    xdotool mousemove --window "$win" "$x" "$y" click 1; sleep 3
    front=$(xdotool getactivewindow)
    import -window "$front" "$work/shots/$name.png"
  else
    import -window "$win" "$work/shots/$name.png"
  fi
  kill "$app" 2>/dev/null; wait "$app" 2>/dev/null
}
player=("$@")
set --

# About is opened from the list of commands (Ctrl+K).
about() {
  local name=$1 theme=$2 mode=$3 look=$4 win app
  rm -rf "$work/data"; mkdir -p "$work/data"
  printf '{"TutorialSkipped":true,"SeenVersion":"9.0.0","Width":1100,"Height":720,"Theme":"%s","ThemeMode":"%s","Look":"%s"}' \
    "$theme" "$mode" "$look" > "$work/data/settings.json"
  "${player[@]}" "$work/songs/1.mp3" >>"$out/app.log" 2>&1 & app=$!
  win=$(timeout 30 xdotool search --sync --onlyvisible --name "RT Media Player" | head -1); sleep 5
  xdotool windowactivate --sync "$win"; sleep 0.5
  xdotool key ctrl+k; sleep 1; xdotool type --delay 80 "About RT"; sleep 1; xdotool key Return; sleep 3
  import -window "$(xdotool getactivewindow)" "$work/shots/$name.png"
  kill "$app" 2>/dev/null; wait "$app" 2>/dev/null
}

# Four to a sheet, each under its name.
sheet() { local to=$1; shift; (cd "$work/shots" && montage -label '%t' -pointsize 18 -tile 2x -geometry +6+6 "$@" "$out/$to.png"); }

for look in Solid Metallic Glass Crystal Sapphire Neon Matte Retro Holographic Carbon; do
  take "$look-light" light light "$look"
  take "$look-dark" dark dark "$look"
done
sheet 1-solid-metallic Solid-light.png Solid-dark.png Metallic-light.png Metallic-dark.png
sheet 2-glass-crystal Glass-light.png Glass-dark.png Crystal-light.png Crystal-dark.png
sheet 3-sapphire-neon Sapphire-light.png Sapphire-dark.png Neon-light.png Neon-dark.png
sheet 4-matte-retro Matte-light.png Matte-dark.png Retro-light.png Retro-dark.png
sheet 5-holographic-carbon Holographic-light.png Holographic-dark.png Carbon-light.png Carbon-dark.png

take contrast-light contrast-light light Neon
take contrast-dark contrast dark Neon
take christmas-neon christmas-dark dark Neon
take parchment-matte sepia light Matte
take crimson-metallic red light Metallic
take solar-carbon blue-orange dark Carbon
take ocean-holographic blue light Holographic
take forest-retro forest dark Retro
sheet 6-contrast-families contrast-light.png contrast-dark.png christmas-neon.png parchment-matte.png
sheet 7-families crimson-metallic.png solar-carbon.png ocean-holographic.png forest-retro.png

# The Theme window (893,16) and Preferences (994,16).
take theme-window-light light auto Solid 893 16
take theme-window-neon dark dark Neon 893 16
take preferences-metallic light light Metallic 994 16
take preferences-retro dark dark Retro 994 16
sheet 8-windows theme-window-light.png theme-window-neon.png preferences-metallic.png preferences-retro.png
about about-light light light Solid
about about-dark dark dark Solid
about about-neon dark dark Neon
about about-metallic light light Metallic
sheet 9-about about-light.png about-dark.png about-neon.png about-metallic.png

cp "$work/shots/"*.png "$out/"
kill "$wm" "$xvfb" 2>/dev/null
echo "$(ls "$work/shots" | wc -l) pictures taken"
