#!/usr/bin/env bash
# Uses the player for real: real files, real key presses and mouse clicks, and the sound that
# comes out is recorded and measured. Runs on a virtual screen with a virtual sound card, so it
# is not a real desktop and nobody hears or sees it.
#
#   bash scripts/try-main-jobs.sh <out folder> <command that starts the player...>
#
# Writes <out>/report.txt (PASS or FAIL, one line a job) and a screenshot after each step.
# Needs: xvfb, xdotool, imagemagick, ffmpeg, pulseaudio, pulseaudio-utils, python3.
set -u
out=$(mkdir -p "$1" && cd "$1" && pwd); shift
work=$(mktemp -d)
report="$out/report.txt"; : > "$report"
failed=0

export DISPLAY=:99
Xvfb :99 -screen 0 1100x720x24 >/dev/null 2>&1 & xvfb=$!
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

app=
start() { "$@" >>"$out/app.log" 2>&1 & app=$!; sleep 9; xdotool mousemove 550 400 click 1; sleep 1; }
quit() { xdotool key ctrl+q; for _ in $(seq 20); do kill -0 "$app" 2>/dev/null || return 0; sleep 0.5; done; kill -9 "$app" 2>/dev/null; return 1; }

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
  import -window root -crop 850x200+230+70 "$work/m1.png"; sleep 1.5
  import -window root -crop 850x200+230+70 "$work/m2.png"
  compare -metric AE "$work/m1.png" "$work/m2.png" null: 2>&1 | awk '{printf "%d", $1}'
}

say() { echo "$1  $2" | tee -a "$report"; [ "$1" = FAIL ] && failed=1; return 0; }
check() { local what=$1; shift; if "$@"; then say PASS "$what"; else say FAIL "$what ($(cat "$work/last" 2>/dev/null))"; fi; }
sounds() { local loud pitch; read -r loud pitch <<<"$(hear)"; echo "loudness $loud, pitch $pitch" > "$work/last"
  [ "$loud" -gt 300 ] && { [ -z "${1:-}" ] || { [ "$pitch" -gt $(($1 - 40)) ] && [ "$pitch" -lt $(($1 + 40)) ]; }; }; }
silent() { local loud pitch; read -r loud pitch <<<"$(hear)"; echo "loudness $loud, pitch $pitch" > "$work/last"; [ "$loud" -lt 60 ]; }
moves() { local n; n=$(moving); echo "$n pixels changed" > "$work/last"; [ "$n" -gt 2000 ]; }
still() { local n; n=$(moving); echo "$n pixels changed" > "$work/last"; [ "$n" -lt 500 ]; }
click() { xdotool mousemove "$1" "$2" click 1; sleep 1.5; xdotool mousemove 550 300; sleep 0.5; }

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
xdotool mousemove 1019 623 mousedown 1 mousemove 975 623 mouseup 1; sleep 1.5; shot 05-volume
read -r after _ <<<"$(hear)"
echo "was $before, now $after" > "$work/last"
check "The volume slider turns the sound down" [ "$after" -lt $((before * 8 / 10)) ]
click 1065 623; shot 06-full-screen
xdotool key Escape; sleep 1.5; shot 07-after-full-screen
xdotool key ctrl+m; sleep 2; shot 08-mini-player
check "Sound goes on in the mini-player" sounds 440
xdotool key ctrl+m; sleep 2
check "Ctrl+Q closes the player" quit

# --- two songs
start "$@" "$work/songs/1 first.mp3" "$work/songs/2 second.mp3"
shot 09-songs
check "Opening two songs plays the first" sounds 660
click 631 623
check "Next plays the second" sounds 990
click 469 623
check "Previous goes back to the first" sounds 660
click 427 623; click 673 623; shot 10-shuffle-repeat
click 427 623; click 673 623; click 673 623
click 893 16; shot 11-theme; xdotool key Escape; sleep 1
click 994 16; shot 12-preferences; xdotool key Escape; sleep 1
xdotool key F1; sleep 2; shot 13-help; xdotool key Escape; sleep 1
check "Sound goes on after Theme, Preferences and Help" sounds
check "Ctrl+Q closes the player again" quit

# --- and again, with nothing named
start "$@"
shot 14-reopened
click 529 623; sleep 2
check "Play after reopening plays what was there" sounds
quit >/dev/null

cp "$work/data/settings.json" "$out/settings-after.json" 2>/dev/null
pulseaudio --kill; kill "$xvfb"; rm -rf "$work"
echo "$(grep -c '^PASS' "$report") passed, $(grep -c '^FAIL' "$report") failed" | tee -a "$report"
exit $failed
