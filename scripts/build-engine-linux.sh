#!/usr/bin/env bash
# Builds the player engine for Linux from source, without any GPL part, so nobody has to install
# VLC. Distributions build VLC and FFmpeg with GPL code, so theirs can't be shipped.
#   scripts/build-engine-linux.sh <output folder>
# Run it on Ubuntu 22.04 (the CI does, in a container), as root: it installs what it needs.
# An older system makes a build that runs on more computers, so don't move it forward lightly.
# The result is <output>/lib (LibVLC, FFmpeg and what they need), the plug-ins in
# <output>/lib/vlc/plugins (where LibVLC looks for them by itself) and <output>/licenses. See docs/player-engine.md.
set -euo pipefail

mkdir -p "$1"
out=$(cd "$1" && pwd)
work=${ENGINE_WORK:-/tmp/engine}
jobs=$(nproc)

ffmpeg_version=4.4.5
vlc_version=3.0.23

export DEBIAN_FRONTEND=noninteractive
apt-get update -qq
# Only libraries under LGPL, BSD, MIT, ISC or similar licences are here (SpeexDSP, BSD, is what keeps
# the sound in step: with only VLC's crude resampler a track change dropped half a second). Don't add liba52, libmad,
# libfaad, x264, x265 or libpostproc: they are GPL.
apt-get install -y -qq --no-install-recommends build-essential pkg-config wget xz-utils ca-certificates \
  patchelf file nasm gettext \
  libasound2-dev libpulse-dev libfreetype-dev libfontconfig-dev libfribidi-dev libharfbuzz-dev \
  libass-dev libdvbpsi-dev libmatroska-dev libebml-dev libmpg123-dev libvorbis-dev libogg-dev libopus-dev \
  libflac-dev libxml2-dev libgnutls28-dev libtag1-dev zlib1g-dev libdav1d-dev libgcrypt20-dev libspeexdsp-dev > /dev/null

mkdir -p "$work" && cd "$work"
fetch() { [ -f "$(basename "$1")" ] || wget -q "$1"; echo "$2  $(basename "$1")" | sha256sum -c -; }
fetch "https://ffmpeg.org/releases/ffmpeg-$ffmpeg_version.tar.xz" "f9514e0d3515aee5a271283df71636e1d1ff7274b15853bcd84e144be416ab07"
fetch "https://download.videolan.org/pub/videolan/vlc/$vlc_version/vlc-$vlc_version.tar.xz" "e891cae6aa3ccda69bf94173d5105cbc55c7a7d9b1d21b9b21666e69eff3e7e0"

prefix="$work/prefix"
rm -rf "$prefix" "ffmpeg-$ffmpeg_version" "vlc-$vlc_version"

tar xf "ffmpeg-$ffmpeg_version.tar.xz"
(
  cd "ffmpeg-$ffmpeg_version"
  # No --enable-gpl and no --enable-nonfree. --disable-autodetect stops it picking up anything else.
  ./configure --prefix="$prefix" --enable-shared --disable-static --disable-programs --disable-doc \
    --disable-autodetect --disable-avdevice --disable-postproc --disable-encoders --disable-muxers \
    --enable-zlib --enable-libdav1d > configure.log
  make -j"$jobs" > make.log 2>&1 || { tail -40 make.log; exit 1; }
  make install > /dev/null
)

tar xf "vlc-$vlc_version.tar.xz"
(
  cd "vlc-$vlc_version"
  # The app draws the picture itself (vmem), so no X, Wayland or GL part is needed.
  PKG_CONFIG_PATH="$prefix/lib/pkgconfig" LDFLAGS="-Wl,-rpath-link,$prefix/lib" BUILDCC=gcc \
  ./configure --prefix="$prefix" --disable-nls --disable-vlc --disable-lua --disable-qt --disable-skins2 \
    --disable-ncurses --disable-a52 --disable-mad --disable-faad --disable-x264 --disable-x26410b \
    --disable-x265 --disable-postproc --disable-xcb --disable-xvideo --without-x --disable-wayland \
    --disable-libva --disable-vdpau --disable-gles2 --disable-avahi --disable-dbus --disable-udev \
    --disable-sout --disable-vlm --disable-addonmanagermodules --disable-update-check \
    --disable-chromaprint --disable-chromecast --disable-bluray --disable-dvdread --disable-dvdnav \
    --enable-vcd --disable-screen --disable-v4l2 --disable-jack --disable-samplerate \
    --disable-srt --disable-goom --disable-projectm --disable-vsxu --disable-libcddb --disable-secret \
    --disable-kwallet --disable-notify --disable-taglib > configure.log \
    || { tail -30 configure.log; exit 1; }
  make -j"$jobs" > make.log 2>&1 || { grep -m5 -B3 " error\|Error " make.log; tail -20 make.log; exit 1; }
  make install > /dev/null 2>&1
)

# Keep the same kinds of plug-in as on Windows (build/libvlc-windows.props).
rm -rf "$out/lib" "$out/licenses"
plugins="$out/lib/vlc/plugins"
mkdir -p "$out/lib" "$plugins" "$out/licenses"
# One file each, under the name it is asked for by: an update package can't be trusted with links.
for part in vlc vlccore avcodec avformat avutil swscale swresample; do
  for file in "$prefix"/lib/lib$part.so.*; do
    [[ $file =~ \.so\.[0-9]+$ ]] && cp -L "$file" "$out/lib/"
  done
done
# Small libraries of VLC's own that some plug-ins share (the sound server's, for one).
for file in "$prefix"/lib/vlc/libvlc_*.so.*; do
  [[ $file =~ \.so\.[0-9]+$ ]] && cp -L "$file" "$out/lib/"
done
for folder in access audio_filter audio_mixer audio_output codec demux packetizer video_chroma \
              video_filter stream_filter stream_extractor meta_engine logger misc text_renderer video_output; do
  [ -d "$prefix/lib/vlc/plugins/$folder" ] || continue
  mkdir -p "$plugins/$folder"
  cp "$prefix/lib/vlc/plugins/$folder"/*.so "$plugins/$folder/" 2>/dev/null || true
done
# Not needed by a player: writing files, other pictures outputs, the effects that are GPL.
find "$plugins/video_output" -type f ! -name 'libvmem_plugin.so' ! -name 'libvdummy_plugin.so' -delete
rm -f "$plugins"/audio_output/libafile_plugin.so "$plugins"/audio_filter/libdolby_surround_decoder_plugin.so \
      "$plugins"/audio_filter/libheadphone_channel_mixer_plugin.so
# The disc reader that comes with --enable-vcd is for Audio CDs (cdda); Video CDs are not played yet.
rm -f "$plugins"/access/libvcd_plugin.so

# Some of VLC's own plug-ins are GPL and say so inside, in the words the Windows test looks for.
# None is one a player needs, so they are left out, and named in the build's output.
marker="GNU General Public License, version"
while IFS= read -r file; do
  echo "Left out, GPL: ${file#"$plugins"/}"
  rm -f "$file"
done < <(grep -rlF "$marker" "$plugins" || true)

# What the engine needs from the system beyond what every Linux desktop has goes along with it.
# These stay the system's: the C library, sound, fonts and their settings.
system='^(ld-linux.*|libc|libm|libdl|libpthread|librt|libresolv|libgcc_s|libstdc\+\+|libasound|libpulse.*|libfontconfig|libfreetype|libz|libdbus-1|libexpat|libsystemd|libX.*|libxcb.*)\.so'
# Only what our own files ask for by name: what the system's libraries need is the system's business.
pass=1
while [ "$pass" = 1 ]; do
  pass=0
  for name in $(find "$out/lib" -type f -name '*.so*' -exec patchelf --print-needed {} \; | sort -u); do
    echo "$name" | grep -Eq "$system" && continue
    [ -e "$out/lib/$name" ] && continue
    from=$(ldconfig -p | awk -v n="$name" '$1 == n && /x86-64/ {print $NF; exit}')
    [ -n "$from" ] || { echo "Missing: $name"; exit 1; }
    cp -L "$from" "$out/lib/$name"
    pass=1
    # The licence text of the package it came from travels with it.
    package=$(dpkg -S "$(readlink -f "$from")" 2>/dev/null | head -1 | cut -d: -f1 || true)
    [ -z "$package" ] || cp "/usr/share/doc/$package/copyright" "$out/licenses/$package.txt" 2>/dev/null || true
  done
done
cp "$work/ffmpeg-$ffmpeg_version/COPYING.LGPLv2.1" "$out/licenses/FFmpeg-LGPL-2.1.txt"
cp "$work/vlc-$vlc_version/COPYING.LIB" "$out/licenses/VLC-LGPL-2.1.txt"

# Each finds its neighbours by where it is, wherever the app is put.
find "$out/lib" -maxdepth 1 -type f -name '*.so*' -exec patchelf --set-rpath '$ORIGIN' {} \;
find "$plugins" -type f -name '*.so' -exec patchelf --set-rpath '$ORIGIN/../../..' {} \;
find "$out/lib" -type f -name '*.so*' -exec strip --strip-unneeded {} +

# The build stops if anything left says it is GPL. LibVLC's core and libgpg-error print the GPL's
# name in help text while being LGPL themselves, which is why the longer words are used.
bad=$(grep -rlE "$marker|libavcodec license: GPL|libavutil license: GPL" "$out/lib" || true)
[ -z "$bad" ] || { echo "GPL code in: $bad"; exit 1; }
# What must be there for a player to be worth shipping.
for needed in demux/libmp4_plugin demux/libmkv_plugin demux/libts_plugin demux/libogg_plugin codec/libavcodec_plugin \
              codec/libsubsdec_plugin codec/liblibass_plugin text_renderer/libfreetype_plugin audio_output/libpulse_plugin \
              audio_output/libalsa_plugin audio_output/libamem_plugin audio_filter/libequalizer_plugin audio_filter/libspeex_resampler_plugin video_output/libvmem_plugin access/libfilesystem_plugin access/libhttps_plugin access/libcdda_plugin; do
  [ -f "$plugins/$needed.so" ] || { echo "No $needed"; exit 1; }
done
grep -q "libavcodec license: LGPL" "$out"/lib/libavcodec.so.* || { echo "FFmpeg does not say LGPL"; exit 1; }
missing=$(find "$out/lib" -type f -name '*.so*' -exec env LD_LIBRARY_PATH="$out/lib" ldd {} + | grep "not found" || true)
[ -z "$missing" ] || { echo "Missing: $missing"; exit 1; }
du -sh "$out"
ls "$out/lib"
find "$plugins" -name '*.so' | wc -l
