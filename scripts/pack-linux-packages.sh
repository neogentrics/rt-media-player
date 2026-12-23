#!/usr/bin/env bash
# Makes the Linux .deb, .rpm and .tar.gz from a published copy of the app (engine already inside).
#   scripts/pack-linux-packages.sh <app folder> <version> <output folder>
# Needs dpkg-deb and rpmbuild. None of these three can replace itself, so each carries the marker
# that makes the app offer the download page when a newer version is out.
set -euo pipefail

app=$(cd "$1" && pwd)
version=$2
mkdir -p "$3"
out=$(cd "$3" && pwd)
root=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d)
# A test build (1.4.0-alpha.1) has to sort before the release it leads to: "~" does that in both.
package_version=${version//-/\~}
name=rt-media-player

# The program and the engine, as they will sit in /opt.
mkdir -p "$work/copy"
cp -a "$app/." "$work/copy/"
printf '%s\n' "$version" > "$work/copy/release-copy.txt"

folder="$work/RTMediaPlayer-$version-linux-x64"
cp -a "$work/copy" "$folder"
tar -C "$work" -czf "$out/RTMediaPlayer-$version-linux-x64.tar.gz" "$(basename "$folder")"

tree="$work/tree"
mkdir -p "$tree/opt/$name" "$tree/usr/bin" "$tree/usr/share/applications" "$tree/usr/share/icons/hicolor/512x512/apps"
cp -a "$work/copy/." "$tree/opt/$name/"
ln -s "/opt/$name/RTMediaPlayer" "$tree/usr/bin/$name"
cp "$root/build/icon.png" "$tree/usr/share/icons/hicolor/512x512/apps/com.recontowers.mediaplayer.png"
sed "s|@EXEC@|/usr/bin/$name|" "$root/build/linux.desktop" > "$tree/usr/share/applications/com.recontowers.mediaplayer.desktop"
chmod -R u+rwX,go+rX,go-w "$tree"

# What the package manager fetches by itself. They are parts of the system (sound, fonts, the
# window system, what .NET needs), not other apps.
mkdir -p "$work/deb"
cp -a "$tree/." "$work/deb/"
mkdir -p "$work/deb/DEBIAN"
cat > "$work/deb/DEBIAN/control" <<CONTROL
Package: $name
Version: $package_version
Architecture: amd64
Maintainer: Recon Towers <noreply@recontowers.com>
Section: video
Priority: optional
Installed-Size: $(du -sk "$tree" | cut -f1)
Depends: libc6 (>= 2.35), libstdc++6, libgcc-s1, libasound2t64 | libasound2, libpulse0, libfontconfig1, libfreetype6, zlib1g, libdbus-1-3, libexpat1, libsystemd0, libx11-6, libice6, libsm6, libxext6, libicu78 | libicu77 | libicu76 | libicu74 | libicu72 | libicu70, libssl3t64 | libssl3
Description: RT Media Player
 Plays your music and video. It carries its own player engine.
Homepage: https://github.com/neogentrics/rt-media-player
CONTROL
dpkg-deb --root-owner-group --build "$work/deb" "$out/${name}_${version}_amd64.deb" > /dev/null

cat > "$work/$name.spec" <<SPEC
# The files are ready made: nothing may strip, rewrite or look for dependencies in them.
%global __os_install_post %{nil}
%global _build_id_links none
%global debug_package %{nil}
Name: $name
Version: $package_version
Release: 1
Summary: Plays your music and video. It carries its own player engine.
License: LicenseRef-Proprietary
URL: https://github.com/neogentrics/rt-media-player
AutoReqProv: no
Requires: glibc, libstdc++, libgcc, alsa-lib, pulseaudio-libs, fontconfig, freetype, libz.so.1()(64bit), dbus-libs, expat, systemd-libs, libX11, libICE, libSM, libXext, libicu, openssl-libs

%description
Plays your music and video. It carries its own player engine.

%install
cp -a "$tree/." %{buildroot}/

%files
/opt/$name
/usr/bin/$name
/usr/share/applications/com.recontowers.mediaplayer.desktop
/usr/share/icons/hicolor/512x512/apps/com.recontowers.mediaplayer.png
SPEC
rpmbuild -bb --target x86_64 --define "_topdir $work/rpm" --define "_binary_payload w6.zstdio" "$work/$name.spec" > "$work/rpm.log" 2>&1 \
  || { tail -30 "$work/rpm.log"; exit 1; }
cp "$work"/rpm/RPMS/x86_64/*.rpm "$out/$name-$version-1.x86_64.rpm"
rm -rf "$work"
