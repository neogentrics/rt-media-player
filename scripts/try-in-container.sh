#!/usr/bin/env bash
# Runs the real-use trial (try-main-jobs.sh) in a throwaway container, for a computer that lacks
# the tools it needs, so that nothing is installed on it. Needs podman and the .NET SDK.
#
#   bash scripts/try-in-container.sh <out folder that isn't there yet> [looks]
set -eu
repo=$(cd "$(dirname "$0")/.." && pwd)
out=$1
mkdir "$out"
out=$(cd "$out" && pwd)
chmod 777 "$out" # the container's own user writes here

dotnet build "$repo/src/ReconMediaPlayer.App" -c Release --nologo -v q
podman build -q -t rmp-try - >/dev/null <<'IMAGE'
FROM mcr.microsoft.com/dotnet/runtime:10.0-noble
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update -qq && apt-get install -y -qq xvfb openbox wmctrl xdotool xinput imagemagick ffmpeg dvdauthor \
    pulseaudio pulseaudio-utils libvlc5 vlc-plugin-base python3 libfontconfig1 libice6 libsm6 >/dev/null && useradd -m tester
IMAGE

player="dotnet /src/src/ReconMediaPlayer.App/bin/Release/net10.0/RTMediaPlayer.dll"
jobs="bash /src/scripts/try-main-jobs.sh /out $player"
[ "${2:-}" = looks ] && jobs="$jobs; bash /src/scripts/look-shots.sh /out/looks $player"
# Without a runtime folder the player can't find the sound server once its settings are moved.
podman run --rm -v "$repo":/src:ro -v "$out":/out rmp-try su tester -c \
  "export XDG_RUNTIME_DIR=/tmp/rt PULSE_LATENCY_MSEC=60; mkdir -m 700 /tmp/rt; cd /tmp && { $jobs; }" >"$out/run.log" 2>&1 || true
cat "$out/report.txt"
