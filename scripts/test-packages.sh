#!/usr/bin/env bash
# Proves the Linux .deb and .rpm on systems that have never had VLC: install on a clean Ubuntu and
# a clean Fedora container, start the app with a sound file, and check it loaded its own engine.
#   scripts/test-packages.sh <folder with the packages>     (needs docker or podman, and ffmpeg)
set -euo pipefail

folder=$(cd "$1" && pwd)
ffmpeg -hide_banner -loglevel error -y -f lavfi -i sine=frequency=440:duration=60 -q:a 7 "$folder/test-tone.mp3"

# Runs inside the container: the app must still be there, with LibVLC and FFmpeg from /opt.
cp "$(dirname "$0")/../tests/media/check.mp4" "$folder/check.mp4"
cat > "$folder/inside.sh" <<'INSIDE'
set -eu
command -v vlc && { echo "VLC is already here, so this proves nothing"; exit 1; }
export HOME=/tmp/home RMP_DATA_DIR=/tmp/data
mkdir -p $HOME
Xvfb :99 > /dev/null 2>&1 &
sleep 3
rt-media-player --check-engine /packages/check.mp4 || exit 1
DISPLAY=:99 rt-media-player /packages/test-tone.mp3 > /tmp/said.txt 2>&1 &
app=$!
sleep 25
kill -0 $app 2>/dev/null || { echo "It closed by itself"; cat /tmp/said.txt; exit 1; }
if grep -q "VLC not found" /tmp/said.txt; then echo "It did not find its engine"; cat /tmp/said.txt; exit 1; fi
for part in libvlc.so.5 libavcodec.so.58 libavcodec_plugin.so; do
  grep -q "/opt/rt-media-player/vlc/.*$part" /proc/$app/maps || { echo "$part was not loaded from the app"; cat /tmp/said.txt; exit 1; }
done
kill $app
echo "Installed, opened and loaded its own engine."
INSIDE

docker=$(command -v docker || command -v podman)
echo "== Ubuntu"
"$docker" run --rm -v "$folder:/packages:ro" docker.io/library/ubuntu:24.04 bash -c '
  set -e; export DEBIAN_FRONTEND=noninteractive
  apt-get update -qq && apt-get install -y -qq --no-install-recommends xvfb /packages/*.deb > /dev/null
  bash /packages/inside.sh'
echo "== Fedora"
"$docker" run --rm -v "$folder:/packages:ro,z" registry.fedoraproject.org/fedora:latest bash -c '
  set -e
  dnf install -y -q xorg-x11-server-Xvfb /packages/*.rpm > /dev/null
  bash /packages/inside.sh'
rm -f "$folder/inside.sh" "$folder/test-tone.mp3" "$folder/check.mp4"
