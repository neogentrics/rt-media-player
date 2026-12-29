#!/usr/bin/env bash
# Uses the player for real: real files, real key presses and mouse clicks, and the sound that
# comes out is recorded and measured. Runs on a virtual screen with a window manager and a virtual
# sound card, so it is not a real desktop and nobody hears or sees it.
#
#   bash scripts/try-main-jobs.sh <out folder> <command that starts the player...>
#
# Writes <out>/report.txt (PASS or FAIL, one line a job) and a screenshot after each step.
# Needs: xvfb, openbox, wmctrl, xdotool, imagemagick, ffmpeg, pulseaudio, pulseaudio-utils, python3.
set -u
out=$(mkdir -p "$1" && cd "$1" && pwd); shift
work=$(mktemp -d)
report="$out/report.txt"; : > "$report"
failed=0

export DISPLAY=:99
Xvfb :99 -screen 0 1400x900x24 >/dev/null 2>&1 & xvfb=$!
sleep 1
openbox >/dev/null 2>&1 & wm=$!
pulseaudio --start --exit-idle-time=-1
pactl load-module module-null-sink sink_name=rec >/dev/null
pactl set-default-sink rec

# A moving picture with a tone and subtitles, and two songs told apart by their pitch.
ffmpeg -v error -f lavfi -i testsrc2=size=640x360:rate=25 -f lavfi -i sine=frequency=440 -t 90 -c:v libx264 -pix_fmt yuv420p -c:a aac "$work/a film.mp4"
printf '1\n00:00:00,000 --> 00:01:30,000\nThese are the subtitles\n' > "$work/a film.srt"
mkdir "$work/songs"
ffmpeg -v error -f lavfi -i sine=frequency=660 -t 60 "$work/songs/1 first.mp3"
ffmpeg -v error -f lavfi -i sine=frequency=990 -t 60 "$work/songs/2 second.mp3"

mkdir -p "$work/data"
printf '{"TutorialSkipped":true,"SeenVersion":"9.0.0","Width":1100,"Height":720,"CalmVisuals":true}' > "$work/data/settings.json"
export RMP_DATA_DIR="$work/data" XDG_CONFIG_HOME="$work/config"

app= win=
start() { "$@" >>"$out/app.log" 2>&1 & app=$!; win=$(timeout 30 xdotool search --sync --onlyvisible --name "RT Media Player" | head -1); sleep 8
  xdotool windowactivate --sync "$win"; sleep 1; }
# Closed as by its close button. Not with Alt+F4: pressed by a script, Alt can stay down after the
# window has gone, and every later key then arrives with Alt.
quit() { wmctrl -i -c "$win"; for _ in $(seq 20); do kill -0 "$app" 2>/dev/null || return 0; sleep 0.5; done; kill -9 "$app" 2>/dev/null; return 1; }
width() { xdotool getactivewindow getwindowgeometry 2>/dev/null | sed -n 's/.*Geometry: \([0-9]*\)x.*/\1/p'; }
wider() { local n; n=$(width); echo "the window in front is $n wide" > "$work/last"; [ "${n:-0}" -gt "$1" ]; }
narrower() { local n; n=$(width); echo "the window in front is $n wide" > "$work/last"; [ "${n:-9999}" -lt "$1" ]; }

# What is coming out of the sound card right now: "<loudness> <pitch in Hz>".
hear() {
  timeout 1.5 parec -d rec.monitor --format=s16le --rate=44100 --channels=1 --raw > "$work/heard.raw" 2>/dev/null
  python3 - "$work/heard.raw" <<'PY'
import array, sys
data = open(sys.argv[1], 'rb').read()
s = array.array('h', data[:len(data) // 2 * 2])[22050:]
if len(s) < 4410:
    print(0, 0)
else:
    loud = int((sum(v * v for v in s) / len(s)) ** 0.5)
    crossings = sum(1 for a, b in zip(s, s[1:]) if a < 0 <= b)
    print(loud, int(crossings * 44100 / len(s)) if loud > 30 else 0)
PY
}

shot() { import -window root "$out/$1.png"; }
# How many pixels of the big screen change in a second and a half.
moving() {
  import -window "$win" -crop 850x200+230+70 "$work/m1.png"; sleep 1.5
  import -window "$win" -crop 850x200+230+70 "$work/m2.png"
  compare -metric AE "$work/m1.png" "$work/m2.png" null: 2>&1 | awk '{printf "%d", $1}'
}

say() { echo "$1  $2" | tee -a "$report"; [ "$1" = FAIL ] && failed=1; return 0; }
check() { local what=$1; shift; if "$@"; then say PASS "$what"; else say FAIL "$what ($(cat "$work/last" 2>/dev/null))"; fi; }
sounds() { local loud pitch; read -r loud pitch <<<"$(hear)"; echo "loudness $loud, pitch $pitch" > "$work/last"
  [ "$loud" -gt 300 ] && { [ -z "${1:-}" ] || { [ "$pitch" -gt $(($1 - 40)) ] && [ "$pitch" -lt $(($1 + 40)) ]; }; }; }
silent() { local loud pitch; read -r loud pitch <<<"$(hear)"; echo "loudness $loud, pitch $pitch" > "$work/last"; [ "$loud" -lt 60 ]; }
moves() { local n; n=$(moving); echo "$n pixels changed" > "$work/last"; [ "$n" -gt 2000 ]; }
still() { local n; n=$(moving); echo "$n pixels changed" > "$work/last"; [ "$n" -lt 500 ]; }
# Positions are inside the player's window, which is 1100 by 720.
click() { xdotool mousemove --window "$win" "$1" "$2" click 1; sleep 1.5; xdotool mousemove --window "$win" 550 300; sleep 0.5; }
drag() { xdotool mousemove --window "$win" "$1" "$3" mousedown 1 mousemove --window "$win" "$2" "$3" mouseup 1; sleep 1.5; }

# Which window has the keyboard.
front() { local n; n=$(xdotool getactivewindow getwindowname 2>/dev/null); echo "the window in front is $n" > "$work/last"; [[ "$n" == "$1"* ]]; }
back() { local id; id=$(xdotool getactivewindow 2>/dev/null); front "" ; [ "$id" = "$win" ]; }
size() { local n; n=$(xdotool getwindowgeometry "$win" | sed -n 's/.*Geometry: \([0-9]*\)x.*/\1/p'); echo "the player is $n wide" > "$work/last"; [ "${n:-0}" -gt "$1" ]; }
# --- a video
start "$@" "$work/a film.mp4"
shot 01-video
check "Opening a video plays its sound" sounds 440
check "The video picture moves" moves
click 529 623; shot 02-paused
check "The Pause button silences it" silent
check "The Pause button holds the picture" still
click 529 623
check "The Play button brings the sound back" sounds 440
click 589 623; shot 03-stopped
check "The Stop button stops the sound" silent
click 529 623; sleep 2
check "Play after Stop plays again" sounds 440
xdotool key space; sleep 1
check "The space bar pauses" silent
xdotool key space; sleep 1.5
check "The space bar plays again" sounds 440
click 560 662; shot 04-jumped
check "Clicking the time bar jumps and keeps playing" sounds 440
click 939 623
check "The mute button silences" silent
click 939 623
check "The mute button brings the sound back" sounds 440
read -r before _ <<<"$(hear)"
drag 1019 992 623; shot 05-volume
read -r after _ <<<"$(hear)"
echo "was $before, now $after" > "$work/last"
check "The volume slider turns the sound down" [ "$after" -lt $((before * 8 / 10)) ]
drag 992 1019 623
click 1065 623; sleep 4; shot 06-full-screen
xdotool key Escape; sleep 1.5; shot 07-after-full-screen
xdotool key ctrl+m; sleep 3; shot 08-mini-player
check "Ctrl+M shows the mini-player" narrower 600
check "Sound goes on in the mini-player" sounds 440
xdotool key ctrl+m; sleep 3; shot 09-back-from-mini
check "Ctrl+M brings the full window back" wider 1000
check "The close button closes the player" quit

# --- two songs
start "$@" "$work/songs/1 first.mp3" "$work/songs/2 second.mp3"
shot 10-songs
check "Opening two songs plays the first" sounds 660
# F1 by its key number (67): asked for by name, xdotool presses Alt first on some keyboard maps.
xdotool key 67; sleep 3; shot 10b-f1
check "F1 opens Help on a freshly opened player" front "Help Center"
front "Help Center" && { xdotool key Escape; sleep 1.5; }
click 631 623
# Sound can reach a container's virtual card a few seconds late, so these wait before they listen.
sleep 3; check "Next plays the second" sounds 990
click 469 623
check "Previous starts the song again when it is under way" sounds 990
click 469 623; click 469 623
sleep 3; check "Previous twice goes back to the first" sounds 660
click 427 623; click 673 623; shot 11-shuffle-repeat
click 427 623; click 673 623; click 673 623
click 893 16; sleep 1; shot 12-theme
check "The Theme button opens Theme" front "Theme"
xdotool key Escape; sleep 1.5
check "Esc closes Theme" back
click 994 16; sleep 1; shot 13-preferences
check "The gear opens Preferences" front "Preferences"
xdotool key Escape; sleep 1.5
check "Esc closes Preferences" back
xdotool key 67; sleep 2; shot 14-help
check "F1 opens Help" front "Help Center"
xdotool key Escape; sleep 1.5
check "Esc closes Help" back
xdotool key space; sleep 1.5
check "Space pauses straight after closing a pop-up" silent
xdotool key space; sleep 1.5
check "Sound goes on after Theme, Preferences and Help" sounds
wmctrl -i -r "$win" -b add,maximized_vert,maximized_horz; sleep 2; shot 15-maximised
check "The window maximises" size 1300
xdotool key ctrl+comma; sleep 2; shot 16-preferences-maximised
check "Preferences grows with the maximised player" wider 1100
xdotool key Escape; sleep 1.5
check "The close button closes the player again" quit

# --- mute from the first moment: everything the card is given while a muted player starts
loudest() { python3 - "$1" <<'PY'
import array, sys
data = open(sys.argv[1], 'rb').read()
s = array.array('h', data[:len(data) // 2 * 2])
print(max([int((sum(v * v for v in s[i:i + 2205]) / 2205) ** 0.5) for i in range(0, len(s) - 2204, 2205)] or [0]))
PY
}
quiet_throughout() { local n; n=$(loudest "$1"); echo "loudest twentieth of a second was $n" > "$work/last"; [ "$n" -lt 60 ]; }
sed -i 's/"Muted": *false/"Muted": true/' "$work/data/settings.json"
grep -q '"Muted": *true' "$work/data/settings.json" || echo "      mute could not be set" | tee -a "$report"
sleep 5; timeout 12 parec -d rec.monitor --format=s16le --rate=44100 --channels=1 --raw > "$work/muted.raw" 2>/dev/null & rec=$!
start "$@" "$work/songs/1 first.mp3" "$work/songs/2 second.mp3"
wait "$rec" 2>/dev/null
check "A player closed muted starts its song without a sound" quiet_throughout "$work/muted.raw"
quit >/dev/null
sed -i 's/"Muted": *true/"Muted": false/' "$work/data/settings.json"
start "$@" "$work/songs/1 first.mp3" "$work/songs/2 second.mp3"
# Next, and mute straight after it, while that song is still starting.
xdotool key n; xdotool key m; sleep 2
check "Mute pressed as a song starts silences it" silent
xdotool key m; sleep 1.5
check "Mute again brings it back" sounds
quit >/dev/null

# --- and again, with nothing named
start "$@"
shot 17-reopened
xdotool key space; sleep 2
check "The play queue is empty after reopening" silent
quit >/dev/null

# --- the visualiser: on the Now playing page it has the page, elsewhere the words sit on a plate
ffmpeg -v error -f lavfi -i anoisesrc=color=pink:amplitude=0.5 -t 60 "$work/noise.mp3"
setting() { sed -i "s/\"$1\": *[^,}]*/\"$1\": $2/" "$work/data/settings.json"
  grep -q "\"$1\": *$2" "$work/data/settings.json" || echo "      $1 could not be set" | tee -a "$report"; }
stage_moves() { import -window "$win" -crop 850x420+230+90 "$work/v1.png"; sleep 1; import -window "$win" -crop 850x420+230+90 "$work/v2.png"
  local n; n=$(compare -metric AE "$work/v1.png" "$work/v2.png" null: 2>&1 | awk '{printf "%d", $1}'); echo "$n pixels changed" > "$work/last"; [ "$n" -gt 2000 ]; }
setting CalmVisuals false
setting ShowQueue false
start "$@" "$work/noise.mp3"
shot 20-visualiser-now-playing
check "The visualiser moves on the Now playing page" stage_moves
quit >/dev/null
setting ShowQueue true
start "$@" "$work/noise.mp3"
shot 21-visualiser-over-the-queue
quit >/dev/null
setting Layout '"Classic"'
start "$@" "$work/noise.mp3"
shot 22-visualiser-classic
quit >/dev/null
setting Layout '"Library"'
setting CalmVisuals true

# --- the colour-safe buttons, to be looked at
sed -i 's/"ColourSafe": *false/"ColourSafe": true/' "$work/data/settings.json"
grep -q '"ColourSafe": *true' "$work/data/settings.json" || echo "      colour-safe could not be set" | tee -a "$report"
start "$@" "$work/songs/1 first.mp3"
shot 18-colour-safe-playing
xdotool key space; sleep 1.5; shot 19-colour-safe-paused
quit >/dev/null

# --- the drive's entry, with a made-up disc (read the way a Mac reads one): to be looked at
sed -i 's/"ColourSafe": *true/"ColourSafe": false/' "$work/data/settings.json"
mkdir -p "$work/volumes/Audio CD"; touch "$work/volumes/Audio CD/.TOC.plist"
for n in 1 2 3; do ffmpeg -v error -f lavfi -i sine=frequency=550 -t $((10 + n)) -ar 44100 -ac 2 "$work/volumes/Audio CD/$n Track.aiff"; done
export RMP_DISC_VOLUMES="$work/volumes"
start "$@"
shot 20-drive-entry
# Its place: under Playlists.
click 60 213; sleep 2; shot 21-drive-page
# The window is still maximised from earlier, so Play all is here.
# Listened to a few seconds in: a track that has just started can drop half a second on a virtual card.
click 240 101; sleep 3; shot 22-disc-playing
check "Play all plays the disc in the drive" sounds 550
quit >/dev/null
unset RMP_DISC_VOLUMES

# --- a home-made DVD in the drive: one press plays the whole main video
"$(dirname "$0")/make-test-dvd.sh" "$work/dvd/HOME_MADE_FILM"
export RMP_DISC_VOLUMES="$work/dvd"
start "$@"
click 60 213; sleep 2; shot 27-dvd-page
# Under the disc's name, so lower than a CD's Play all.
click 240 129; sleep 3; shot 28-dvd-playing
check "Play the DVD plays the main video" sounds 440
sleep 19; shot 29-dvd-second-part
check "The DVD plays on into its second part" sounds 550
click 911 848; sleep 2; shot 30-dvd-jumped
check "Jumping forward on the time bar reaches the third part" sounds 660
click 454 848; sleep 2; shot 31-dvd-jumped-back
check "Jumping back on the time bar reaches the first part" sounds 440
quit >/dev/null
unset RMP_DISC_VOLUMES

# --- a made-up DVD with menus: its opening and menus, as a DVD player plays it
im=$(command -v magick || command -v convert)
# The places on the screen of one colour, as a mask; how many there are; and the box round them.
picture() { import -window root "$work/screen.png"
  "$im" "$work/screen.png" -alpha off -fuzz 18% -fill black +opaque "$1" -fill white -opaque "$1" -morphology Open Square:2 "$work/mask.png"; }
shows() { local n; picture "$1"; n=$("$im" "$work/mask.png" -format '%[fx:int(mean*w*h)]' info:); echo "$n places of $1" > "$work/last"; [ "${n:-0}" -gt "${2:-40000}" ]; }
box() { picture "$1"; "$im" "$work/mask.png" -trim -format '%w %h %X %Y' info: | tr -d '+'; }
# A click at a place in the disc's picture (720 by 480), found by the colour that fills it.
click_in() { local w h x y; read -r w h x y <<<"$(box "$1")"; xdotool mousemove $((x + $2 * w / 720)) $((y + $3 * h / 480)) click 1; sleep 1; xdotool mousemove 5 5; }
lit_on_the_right() { local w h x y lw lh lx ly; read -r w h x y <<<"$(box '#ff00ff')"; shows '#ffff00' 1500 || return 1
  read -r lw lh lx ly <<<"$(box '#ffff00')"; echo "lit from $lx, picture from $x, $w wide" > "$work/last"; [ "$lx" -gt $((x + w / 2)) ]; }
RMP_TEST_SCENE_SECONDS=30 bash "$(dirname "$0")/make-test-menu-dvd.sh" "$work/menus/MENU_FILM"
export RMP_DISC_VOLUMES="$work/menus"
start "$@"
click 60 213; sleep 2
click 240 129; sleep 6; shot 32-dvd-title-menu
check "A DVD with menus shows its title menu after its opening" shows '#ff00ff'
xdotool key Right; sleep 1; shot 33-dvd-button-two
check "The arrow key lights the next button" lit_on_the_right
xdotool key Return; sleep 4; shot 34-dvd-scene-menu
check "Enter on Scenes opens the scene menu" shows '#00ffff'
sleep 7
check "The scene menu goes round" shows '#00ffff'
click_in '#00ffff' 520 330; sleep 5; shot 35-dvd-scene-two
check "A click on the second scene plays the film from there" sounds 550
xdotool key d; sleep 4; shot 36-dvd-disc-menu
check "D opens the disc's menu during the film" shows '#00ffff'
xdotool key d; sleep 5
check "D again goes back to the film" sounds 550
sleep 30; shot 37-dvd-title-menu-again
check "The film's end leads back to the title menu" shows '#ff00ff'
quit >/dev/null
unset RMP_DISC_VOLUMES

# --- a made-up USB stick: its entry, playing from it, and taking it out
mkdir -p "$work/usb/CAR STICK/Music"
ffmpeg -v error -f lavfi -i sine=frequency=770 -t 40 "$work/usb/CAR STICK/Music/Road Song.mp3"
export RMP_USB_VOLUMES="$work/usb"
start "$@"
shot 23-usb-entry
click 60 213; sleep 2; shot 24-usb-page
click 240 101; sleep 3; shot 25-usb-playing
check "Play all plays what is on the stick" sounds 770
rm -rf "$work/usb/CAR STICK"; sleep 6; shot 26-usb-gone
quit >/dev/null
unset RMP_USB_VOLUMES

cp "$work/data/settings.json" "$out/settings-after.json" 2>/dev/null
pulseaudio --kill; kill "$wm" "$xvfb"; rm -rf "$work"
echo "$(grep -c '^PASS' "$report") passed, $(grep -c '^FAIL' "$report") failed" | tee -a "$report"
exit $failed
