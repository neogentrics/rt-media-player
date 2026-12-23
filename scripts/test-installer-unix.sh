#!/usr/bin/env bash
# Proves the Mac or Linux installer: install an old build, open it, update it in place from a
# newer one, and open it again. It installs for real, so it is meant for a CI machine.
#   scripts/test-installer-unix.sh <output folder>
# Linux needs a display (run it under xvfb-run). Both need VLC and vpk.
# What is left in <output folder> is the newer build, as a person would download it.
set -euo pipefail
# A step that fails says where, rather than only that something did.
trap 'echo "::error::test-installer-unix.sh stopped at line $LINENO"' ERR

out=${1:?give a folder for the downloads}
cd "$(dirname "$0")/.."
run=${GITHUB_RUN_NUMBER:-1}
old=0.1.0-alpha.0.$run
new=0.1.0-alpha.1.$run
work=$(mktemp -d)

bash scripts/pack-unix.sh "$old" "$work/old"
bash scripts/pack-unix.sh "$new" "$out"

# On a Mac the updater writes what it did to a log, which is the only way to see why it failed.
fail() {
  echo "::error::$1"
  [ -f "$work/said.txt" ] && cat "$work/said.txt"
  echo "Copies still running:"; pgrep -fl RTMediaPlayer || true
  [ "$(uname -s)" != Darwin ] || { ls -ld "${bundle:-/Applications}"; find "$HOME/Library/Logs" "$HOME/Library/Caches/velopack" /tmp -iname '*.log' 2>/dev/null | grep -i -E 'velopack|recontowers' | while read -r log; do echo "== $log"; tail -40 "$log"; done; }
  exit 1
}

# Still there after twenty seconds, and not showing the window that asks for VLC.
opens() {
  "$app" > "$work/said.txt" 2>&1 & local pid=$!
  sleep 20
  kill -0 "$pid" 2>/dev/null || fail "It closed by itself"
  kill "$pid"; wait "$pid" 2>/dev/null || true
  if grep -q "VLC not found" "$work/said.txt"; then fail "It did not find VLC"; fi
  echo "It opened, found VLC and stayed open."
}

case "$(uname -s)" in
Linux)
  # The data folders are this test's own, so it can look at what the app wrote.
  export XDG_DATA_HOME="$work/data"
  mkdir -p "$work/home-apps"
  app="$work/home-apps/RTMediaPlayer.AppImage"
  cp "$work/old"/*.AppImage "$app"
  version() { (cd "$(mktemp -d -p "$work")" && "$app" --appimage-extract usr/bin/sq.version > /dev/null && grep -o '<version>[^<]*' squashfs-root/usr/bin/sq.version | cut -d'>' -f2); }
  ;;
Darwin)
  # For this person only. A copy installed for everyone belongs to root, so macOS asks for an
  # administrator's password before an update can replace it, which no test machine can type.
  installer -pkg "$work/old"/*.pkg -target CurrentUserHomeDirectory > /dev/null || fail "The package won't install for one person"
  bundle=""
  for place in /Applications "$HOME/Applications"; do
    found=$(find "$place" -maxdepth 1 -name 'RT Media Player*.app' 2>/dev/null | head -1 || true)   # one of the two folders may not exist
    [ -z "$found" ] || bundle=$found
  done
  [ -n "$bundle" ] || fail "The package installed nothing in either Applications folder"
  echo "Installed at $bundle"
  # The package may open the app when it finishes. While another copy runs, no update is put in
  # (it could be playing), so close that one first.
  sleep 10
  if pgrep -x RTMediaPlayer > /dev/null; then echo "The installer had opened the app; closing it."; pkill -x RTMediaPlayer; sleep 3; fi
  app="$bundle/Contents/MacOS/RTMediaPlayer"
  version() { grep -o '<version>[^<]*' "$bundle/Contents/MacOS/sq.version" | cut -d'>' -f2; }
  ;;
*) echo "Linux or macOS only"; exit 1 ;;
esac

# Said, not failed: the app is only signed ad hoc, and what has to hold is that it runs. This records
# what macOS makes of the signature as installed and again after an update.
signature() {
  [ "$(uname -s)" = Darwin ] || return 0
  codesign --verify "$bundle" 2>&1 || echo "::warning::macOS does not verify the bundle's signature ($1)"
  codesign -dv "$bundle/Contents/MacOS/RTMediaPlayer" 2>&1 | grep -E "Identifier|flags|Signature|Sealed|Info.plist" || true
  ls "$bundle/Contents" "$bundle/Contents/_CodeSignature" 2>&1 | tr '\n' ' '; echo
}

[ "$(version)" = "$old" ] || fail "Installed $(version), not $old"
signature "as installed"
opens
if [ "$(uname -s)" = Linux ]; then
  entry="$XDG_DATA_HOME/applications/com.recontowers.mediaplayer.desktop"
  grep -q "$app" "$entry" || fail "No menu entry for the AppImage at $entry"
fi

RMP_UPDATE_FEED="$out" "$app" --update
for _ in $(seq 60); do
  [ "$(version 2>/dev/null)" = "$new" ] && break
  sleep 2
done
[ "$(version)" = "$new" ] || fail "Still $(version) after updating, not $new"
echo "Updated in place from $old to $new."
opens
signature "after the update"

# And with no VLC it stays open to say so. VLC is moved aside for this, so only on a CI machine.
if [ -n "${CI:-}" ]; then
  case "$(uname -s)" in
  Linux) vlc=$(readlink -f "/usr/lib/$(uname -m)-linux-gnu/libvlc.so.5"); move=(sudo mv) ;;
  Darwin) vlc=/Applications/VLC.app; move=(sudo mv) ;;
  esac
  "${move[@]}" "$vlc" "$vlc.away"
  trap '"${move[@]}" "$vlc.away" "$vlc"' EXIT
  "$app" > "$work/said.txt" 2>&1 & pid=$!
  sleep 20
  kill -0 "$pid" 2>/dev/null || fail "Without VLC it closed by itself"
  kill "$pid"; wait "$pid" 2>/dev/null || true
  grep -q "VLC not found" "$work/said.txt" || fail "Without VLC it did not say so"
  echo "Without VLC it stayed open and said so."
  "${move[@]}" "$vlc.away" "$vlc"
  trap - EXIT
fi
rm -rf "$work"
