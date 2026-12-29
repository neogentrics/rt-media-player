---
title: RT Media Player Roadmap
subtitle: A skinnable media player for the desktop
author: Recon Towers Dev Department
date: 2026-12-01
tags: [roadmap, planning]
---

# Roadmap

RT Media Player plays your music, videos, audiobooks and discs, in a window that can look like anything. It is a Recon-branded extra app: it has no job in the RT apps' writing and publishing workflow, but it is the place to *listen* to what they make (an audiobook from RT Audio Studio, for one). Building started on 7 December 2026.

This plan was written on 1 December 2026. The reasons for the main choices are in the [design note](docs/design-note.md), and the owner's answers are in [decisions](docs/decisions.md). Step zero is done and the [third alpha is out](https://github.com/neogentrics/rt-media-player/releases/tag/v0.1.0-alpha.3), with clearer buttons and the Crystal look. What step zero found is in the [design note](docs/design-note.md) and [the player engine](docs/player-engine.md).

> [!TIP]
> This file is written in Markdown, so it looks best opened in RT Markdown Reader.

**Legend:** 🙋 asked for in the owner's [specification](MEDIA_PLAYER_SPECIFICATION.md) · 🛡️ needs a legal or safety check first · Size: **S** ≈ a day, **M** ≈ a few days, **L** ≈ a week or more

**Version numbers:** as the owner set them out. **x.0.0** is an official version, **0.x.0** is a release of new and basic features, and **0.0.x** is a patch. The first real release was **1.0.0**. 1.1.0 to 1.4.0 went to the typefaces, Intel Macs, the Mac and Linux installers and the built-in player engine, so the planned features were renumbered on 23 December 2026: the library, "v1.5" in older notes, is **1.5.0**, and the rest follow it. Below, "v1.10" is short for 1.5.0. Patches aren't planned ahead. The next official version, 2.0.0, is kept for a change as big as a new kind of app. A release is only a release once it has a tag and a page on GitHub's Releases list; until then it is *Planned* or *Built*. The old, never-released `0.1.0-alpha` skeleton has no tag and is not reused.

**The shape of the plan:** a plain, solid player first, then the things that make it Recon's. Skins, discs and rare formats come after the player already does its everyday job well. If work stops after any release, what's there still works on its own.

**Every release must:** install on a clean computer with nothing else set up, update from the release before it without losing anything, pass its automated tests on Windows, Mac and Linux, have contrast and button-name checks passing in every theme, and ship with an up-to-date `THIRD_PARTY_NOTICES.md`. No release without the owner's yes.

| Release | Theme | Status |
|---|---|---|
| [Step zero](#step-zero--prove-the-hard-parts) | Prove the hard parts | ✅ Done |
| [First alpha](#first-alpha--0101-alpha1) | A plain player you can use every day | ✅ Released 8 December 2026, since replaced by the second alpha |
| [Second alpha](#second-alpha--0101-alpha2) | The new look: three layouts and a menu bar | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v0.1.0-alpha.2) 8 December 2026, a Windows test build |
| [Next update](#next-update--010-alpha3) | Clearer buttons and the Crystal look | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v0.1.0-alpha.3) 9 December 2026, a Windows test build |
| [v1.0](#v10--play-it) | Play it: the alpha, finished (Windows complete) | ✅ Released 22 December 2026 |
| 1.1.0 – 1.4.0 | Typefaces, Intel Macs, Mac and Linux installers and updates, the engine built in | ✅ Released 22–23 December 2026 |
| 1.4.1 | Fixes: muted slider, hovered row, sidebar highlight, and closing never loses a playlist | ✅ Released |
| [v1.5](#v15--your-library) | Your library, search, playlists, and proper Settings and Help | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.5.0) 23 December 2026 |
| [v1.6](#v16--smart-lists-and-tags) | Smart lists and more playlist formats | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.6.0) 23 December 2026 |
| [v1.7](#v17--audiobooks) | Audiobooks: pick up where you stopped | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.7.0) 23 December 2026 |
| [v1.8](#v18--audio-cds) | Audio CDs | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.11.0) 24 December 2026, in 1.11.0; not yet tried with a real disc |
| [v1.9](#v19--sound) | Sound: equaliser, gapless, volume levelling | ✅ Equaliser and even volume [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.11.0) 24 December 2026, in 1.11.0; gapless and crossfade still to come |
| [v1.10](#v110--skins) | Skins and the mini-player | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.11.0) 24 December 2026, in 1.11.0 |
| [v1.11](#v111--visualisers) | Visualisers | ✅ [Released](https://github.com/neogentrics/rt-media-player/releases/tag/v1.11.0) 24 December 2026, in 1.11.0 |
| [v1.12](#v112--the-suite) | Working with the other apps | Released 24 Dec (1.12.0, and 1.12.1 with window fixes); "link all" waits for recon-core |
| [v1.13](#v113--video-discs) | DVDs, Blu-ray and video discs, and drives in the sidebar ([#103](https://github.com/neogentrics/rt-media-player/issues/103), [#104](https://github.com/neogentrics/rt-media-player/issues/104)) | Planned, 🛡️ |
| [v1.14](#v114--usb-drives) | USB drives ([#104](https://github.com/neogentrics/rt-media-player/issues/104)) | Playing from them is out (1.14.0); copying to them is planned |
| [v1.15](#v115--shared-theme) | Colour families and redrawn looks, shared with the other apps | Out (1.15.0) |
| [v1.16](#v116--support-button) | A Support us on Patreon button in About | Out (1.16.0) |
| [v1.17](#v117--dvds-play) | DVDs play from the drive ([#126](https://github.com/neogentrics/rt-media-player/issues/126)) | Out (1.17.0) |
| [v1.18](#v118--visualiser-colours) | Visualiser colours, shared theme 0.14.1 ([#125](https://github.com/neogentrics/rt-media-player/issues/125)) | Built, not yet published |
| [v1.19](#v119--dvd-menus) | The DVD's own menu ([#126](https://github.com/neogentrics/rt-media-player/issues/126)) | Built, not yet published |
| [v1.20](#v120--copying-cds) | Copying Audio CDs to files | Planned, 🛡️ |
| [v1.21](#v121--tracker-and-game-music) | Tracker and game music | Planned |
| [v1.22](#v122--watched-folders-and-album-information) | Watched folders and album information ([#95](https://github.com/neogentrics/rt-media-player/issues/95), [#99](https://github.com/neogentrics/rt-media-player/issues/99), [#100](https://github.com/neogentrics/rt-media-player/issues/100)) | Planned |
| [v1.23](#v123--more-visualisers) | More visualisers ([#98](https://github.com/neogentrics/rt-media-player/issues/98)) | Planned |
| [Later](#later--only-if-needed) | Only if needed | Ideas |
| [Ongoing](#ongoing--polish--distribution) | Polish & distribution | Ongoing |

## Step zero — Prove the hard parts

Not a release. Five things decide whether the plan works, and each is cheap to test now and expensive to find out later. Each is a small throw-away program, tried on Windows, Mac and Linux, with the result written into [the design note](docs/design-note.md).

| Task | Size | Details |
|---|:-:|---|
| Project setup | M | Move the skeleton to the current long-term .NET (10; 8 stopped getting security fixes on 10 November 2026). Add tests, CI on all three systems, a `THIRD_PARTY_NOTICES.md`, and remove the plugin and skin code that isn't wired to anything. |
| Video under a skinned window | L | Play a video in a window with an odd shape and see-through corners, with buttons *on top of* the picture. On some systems a video is drawn in its own little window that sits above everything, so the buttons vanish. The test shows which method works on each system. |
| What is actually in the player we'd ship | S | Read the exact LibVLC package we'd ship and list every part and its licence. In particular: is any part GPL, and does the DVD-menu part come in the licence-safe build, and does the Blu-ray part? Settles whether v1.13 can exist as planned. 🛡️ |
| Hear it and see it | M | Get the sound out of the player as numbers, for the equaliser and the visualiser, while it still plays in step with the picture on all three systems. |
| Tests that need no media we don't own | S | Make tiny test sound and picture files in the tests themselves, so the repository never holds a copyrighted file. |

## First alpha — `0.1.0-alpha.1`

**Released on 8 December 2026, and since replaced by 0.1.0-alpha.2.** 🙋 A test build for the owner and a friend, on Windows first (decision 8). It does one job: play what you have, well. No skins, no library, no discs. Useful the day it's installed.

| Feature | Size | Details |
|---|:-:|---|
| ✅ 🙋 Play audio and video | L | Open a file, a folder or a drag-and-drop; play, pause, stop, seek, volume, mute, speed 0.5× to 2×, full screen. Plays what the player engine plays, with a published list of what was tried. |
| ✅ Play queue | M | The list of what's next: add, remove, reorder, shuffle, repeat. Saved as M3U or M3U8 and loaded from them. A playlist that points at another computer asks once before opening those files (decision 14). |
| ✅ Subtitles and tracks | M | Pick the audio track and subtitle track; load an `.srt`, `.vtt` or `.ass` file next to the video; change size and colour. |
| ✅ Now playing | S | Title, artist, album and cover, read from the file's tags. Falls back to the file name. |
| ✅ Remember where you were | S | Reopen the last queue, position and window size. |
| ✅ Keyboard for everything | S | Space, arrows, `F` for full screen, `M` for mute, and every command by name from `Ctrl+K`, like the other apps. |
| ✅ Looks like the rest of the suite | M | The shared Recon themes and the Solid, Metallic and Glass looks, taken in from `recon-theme` (see the [design note](docs/design-note.md)). Auto follows the system. |
| ✅ Open With | S | Registers as a choice for the common audio and video types. It never takes them over unasked. |
| ✅ Installer | M | Windows installer. Installed once: later versions arrive as updates and keep the settings and the queue. |
| ✅ Updates | M | The installed app finds, downloads and installs new versions, shows the suite's one update notice and never interrupts playback. In the alpha so that moving to 1.0 needs no reinstall: a test build finds normal releases too. |

**Test:** play a tiny made-up audio file and a tiny made-up video file to the end; seek in both; load a queue from M3U and save it back unchanged; switch every theme and look and check contrast and button names; close and reopen and land at the same second; update an installed build to a newer one from a test feed without losing the queue.

## Second alpha — `0.1.0-alpha.2`

**[Released](https://github.com/neogentrics/rt-media-player/releases/tag/v0.1.0-alpha.2) on 8 December 2026**, as a Windows test build.

🙋 The owner tried the first alpha: it works, but looks like a box that plays music. This release is only about how it looks and where things are (decision 15).

| Feature | Size | Details |
|---|:-:|---|
| 🙋 A menu bar | S | File, Play, View, Tools and Help, with the keys shown beside each command. |
| 🙋 Controls with depth | M | Raised round buttons, a glossy round play button and shaded bars, in every theme. High Contrast stays flat. |
| 🙋 Three layouts | L | Library (the usual one), Classic and Compact, switched from the View menu or Settings. No control that does nothing: library sections and sound bars come with their own releases. |
| 🙋 A Settings window | S | Layout, theme, look, subtitle look and updates in one place. |

**Test:** each layout in screenshots, lined up at its usual and smallest size; every theme and look keeps words and button marks readable; switching layout never stops what is playing.

## Next update — `0.1.0-alpha.3`

🙋 The owner's rule of 8 December 2026: every app takes the shared themes `v0.5.0` in its very next update, and no release goes out without it. **[Released](https://github.com/neogentrics/rt-media-player/releases/tag/v0.1.0-alpha.3) on 9 December 2026**, as a Windows test build: the shared themes at `v0.5.0` with the clearer buttons and Crystal, the Library bottom bar lined up, and the song-length fix for silent variable-rate MP3s.

| Feature | Size | Details |
|---|:-:|---|
| ✅ Buttons that stand apart | S | Every button takes the shared colour from across the colour wheel and is easy to tell from what is behind it, in every theme and look, to the shared contrast figures (a test checks 3:1 against the bar). The play button keeps the accent. High Contrast keeps its own. |
| ✅ The Crystal look | M | A fourth look beside Solid, Metallic and Glass, from the shared numbers (`crystal-colors.json`, `crystal.json`): slanted facets over a cut bar, a bright edge and glow, round buttons with a faceted rim and a play button in the accent. High Contrast stays flat. Sapphire, the blue version with orange buttons, is a fifth look. Not carried over yet: the tab layer, the Settings window's own facets, and the wells round text boxes. |
| ✅ Library bottom bar lined up | S | The cover, the play controls and the speed and volume controls now sit on one line, with the seek bar under the play controls. |

**Test:** every theme in all four looks keeps words and button marks readable, checked in screenshots of all three layouts.

## Fourth alpha — `0.1.0-alpha.4`

15 December 2026: the shared themes at `v0.6.0` with five more looks, a portable Windows zip with a checksum, and the first Mac (Apple silicon) and Linux downloads.

What v1.0 still needs after it: a person trying the Mac and Linux builds, real installers for both (and VLC shipped inside them), Help Center and tutorial, Spanish, French and German, hardware video decoding with its switch, and Open a web address.

## Fifth alpha — `0.1.0-alpha.5`

18 December 2026: the app is renamed **RT Media Player**, in the RT Essentials family (with RT Calculator and RT Photos). Alphas you already have update in place and keep their folder; new downloads install to a new RT Media Player folder; both work. Settings and the queue stay where they were. Nothing else changes.

## Follow-up — retire the old install folder

After 1.0, as its own tested release. **Not part of 1.0.** Until then both folders work side by side, and an alpha is updated in place.

- On an update inside the old folder, the app (old id) downloads the new-id package, then closes itself.
- A helper (the new id's `Update.exe`) installs the new folder while the old one is closed. The old folder is left untouched until the new one has started once and reported OK.
- Shortcuts (desktop, Start menu), file associations and the App Link installed file are re-pointed to the new folder. The person's data is shared and never moved.
- If any step fails (install, first start, re-pointing), roll back: the old folder, shortcuts and associations stay as they were, and the app says so once. Only after a successful first start in the new folder is the old one removed, and only the old program folder, never the data.

**Test:** update from the real previous alpha on a clean Windows runner; kill the helper at every step and prove the old install still starts after each failure.

## v1.0 — Play it

**Released on 22 December 2026.** The alpha, finished, with Windows complete. Mac and Linux are plain downloads in 1.0; their installers and updaters came in 1.3.0 (the owner accepted this on 22 December).

| Feature | Size | Details |
|---|:-:|---|
| ✅ Windows installer and updates | L | Installer, updates in place for alphas and new downloads, the card with Restart to update and Later. Mac and Linux installers and updates came in 1.3.0. |
| ✅ Help Center, tutorial and About | M | In the same order as the other apps' Help menu: *Help Center* (`F1`: a home page and nine searchable guides, plain Markdown files in `help/`, buttons that jump to a setting), *Tutorial* (a hands-on tour with a practice sound, offered on the first start and to anyone updating from an alpha, skippable, resumable, replayable), *Check for Updates…*, *About RT Media Player* (version, portable mark, four links, details to copy, licence and notices). The command palette (`Ctrl+K`) was already there. |
| ✅ Checked for access and languages | M | Every button and control has a name for a screen reader, and a test keeps it so. Every theme and look passes WCAG AA for the page, the bars, the quieter words, a chosen row and the accent, and High Contrast (which Windows turns on by itself) is held to 7:1. Nothing on the bars is faded. Everything works from the keyboard (Tab reaches every control, `Ctrl+K` every command). All words live in one table, `words.tsv`: English, Spanish, French and German, picked in Settings (Language) or taken from the computer, and changed at once without a restart. Tests fail until a new phrase has all four. **Not done:** the Help Center guides are English only; the theme and look names stay as the shared names; the Spanish, French and German were written by Claude and want a native reader; a real screen reader and Windows High Contrast were not tried. |
| ✅ Open a web address | S | File, *Open web address* (`Ctrl+L`): paste a link (http or https) to a video, audio file or radio stream and play it. Only when the person does it: nothing is fetched in the background, and a playlist or a saved queue still never makes the app reach out by itself. Links with a name and password in them are refused. |
| ✅ Hardware video decoding (switch) | M | A switch in Settings, Tools and the command list. Built and tested for not breaking playback, but **off by default** until it has been tried on real hardware: with it on, the engine could not draw subtitles on a Mac. Turning it on by default needs that try on Windows (subtitles, a 4K file). |
| ✅ Installed file | S | Writes `installed/rt-media-player.json` in the App Link folder so the other apps can find it. App Link itself stays off until v1.12. |
| ✅ Crash-safe | S | If a file can't be played, damaged ones included, the app says which file and carries on with the next one. |

**Test:** the alpha's tests on all three systems; install on a clean machine, update from the installed alpha to this one, with no reinstall and without losing the queue; a broken file in the middle of a queue is skipped with a message.

## v1.5 — Your library

**Released on 23 December 2026** as 1.5.0.

What Windows' own Media Player has and this app doesn't ([#78](https://github.com/neogentrics/rt-media-player/issues/78)), with a proper Settings window and Help Center ([#77](https://github.com/neogentrics/rt-media-player/issues/77)).

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Music and video library | L | Tell it which folders hold your media. It reads titles, artists, albums, years, genres and covers into Songs, Albums, Artists and Videos, with sorting, a genre filter and Shuffle and play. A local database, nothing leaves the computer. |
| 🙋 Home | M | Recently played, with a choice not to remember anything. |
| 🙋 Search | S | Across the whole library. |
| 🙋 Playlists | M | Saved playlists kept apart from the play queue: make, rename and delete them. Import and export M3U and M3U8. |
| 🙋 Cover art tiles | M | From the files' own covers. Any lookup online is off until the person turns it on. |
| 🙋 Settings in sections | M | Playback, sound output device, subtitles, video, library folders, file types to open with this app, updates. |
| 🙋 Help Center lines and the Theme button | S | Dividers between the list, the page and the sections; the suite's Theme button and picker. |

**Not built:** looking covers up online. It would send album and artist names to an outside service, which waits for the owner to choose one.

**Test:** a library of 2,000 made-up files opens fast and searches instantly; a folder removed from disk is shown as missing, not lost.

## v1.6 — Smart lists and tags

**Released on 23 December 2026** as 1.6.0, without tag editing or `.cue` sheets. `.cue` sheets came in 1.7.0; tag editing is still to do.

| Feature | Size | Details |
|---|:-:|---|
| Smart lists | M | Recently added, most played, never played, and "genre is …". |
| Edit tags | M | Change the tags and cover of one file or a whole album, with Undo. Writes only when the person saves. Because saving changes the original file, the owner is asked before it is built. **Not in 1.6.0.** |
| More playlist formats | M | PLS, XSPF and WPL; `.cue` sheets open as one album. **1.6.0 has PLS, XSPF and WPL; `.cue` sheets came in 1.7.0.** |

**Test:** import a playlist from each format and export it back; edit tags on a copy and read them back.

## v1.7 — Audiobooks

**Released on 23 December 2026** as 1.7.0. Checked by the automated tests and on a Linux virtual machine; not yet tried by hand on a real computer.

The listening side of what RT Audio Studio makes, and it works with any audiobook. It doesn't edit sound: that stays in Audio Studio.

| Feature | Size | Details |
|---|:-:|---|
| Pick up where you stopped | M | Every long file remembers its place, even after the app was closed. |
| Chapters | M | Shows and jumps by the chapters inside an `.m4b`, and by the numbered files in a folder, as one book. |
| Bookmarks and notes | S | Mark a place, name it, jump back. |
| Speed with natural voice | S | 0.5× to 3×, with the pitch kept. |
| Sleep timer | S | Stop in 15, 30, 60 minutes or at the end of the chapter, fading out. |
| Skip back and forward | S | By 15 or 30 seconds, one key. |

**Test:** a made-up three-chapter `.m4b` and a folder of three numbered files both show three chapters; stop in the middle, close, reopen, land within a second; the sleep timer fades and stops.

## v1.8 — Audio CDs

🙋 🛡️ The disc itself, with no copying yet. The owner's Windows PC has a drive and he has discs, so this is tested for real there (decision 11). Mac and Linux drives are untested and the notes say so.

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Play an Audio CD | L | Detects a disc being put in, lists the tracks, plays them, and ejects. |
| Track names | M | From the disc's own text when it has some. Optionally looked up on MusicBrainz, off until the person turns it on, and nothing but the disc's number is sent. |
| Mixed discs | S | Audio tracks and data files on one disc both show. |
| Disc in the library | S | A disc you've seen stays in your recent discs, with the names you saw. |

**Test:** a real disc on Windows, Mac and Linux, including a scratched one that must not freeze the app; with no internet the names are the track numbers, and nothing hangs.

## v1.9 — Sound

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Equaliser | M | Ten bands and a preamp, with presets, per file or for everything. |
| Gapless and crossfade | M | No silence between the tracks of an album; an optional blend between tracks. |
| Even volume | M | Reads and uses ReplayGain tags; can measure them for a folder. |
| Choose the speakers | S | Pick the output device and change it while playing. |

**Test:** an equaliser band at +12 dB raises a made-up tone by 12 dB (measured); two tone files play back to back with no gap longer than a few milliseconds; ReplayGain brings two files of different loudness to the same level.

## v1.10 — Skins

🙋 The idea that gives the app its name. Skins are *data*, not programs (decision 4), so a skin can't run code.

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Shaped windows | L | A window with any outline and see-through parts, that still moves, resizes where allowed, and answers clicks only where it's drawn. |
| 🙋 `.reconskin` loader | L | Reads the skin's pictures and layout, rejects anything malformed or oversized, and switches skins live with no restart. |
| Two stock skins | L | A classic one in the spirit of the old Windows players, and a modern one that follows the theme. Original artwork, nothing copied. |
| Mini-player | M | A small always-on-top strip with the essentials and a track ticker. |
| Make-a-skin guide | S | A page in the Help Center on how to make a skin, with a tiny example. |
| Switch back | S | The plain window is always one key away, and the app opens plain if a skin fails to load. |

**Test:** load a good skin, a skin with a missing picture, a skin larger than the limit and a skin whose paths try to escape its folder; the first works and the other three are refused with a message that names the problem. Click through the see-through parts on all three systems.

## v1.11 — Visualisers

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Visualiser window | M | A canvas that moves with the sound: bars, a scope and one flowing effect, in the app's colours. |
| Skin-friendly | S | A skin can put the visualiser where it likes. |
| Calm mode | S | Off for people who asked their system for less motion, and a switch to turn it off. |

**Test:** a made-up tone at 1 kHz lights the bar for 1 kHz and no other; calm mode stops all movement.

## v1.12 — The suite

| Feature | Size | Details |
|---|:-:|---|
| App Link, off until turned on | M | The same rules as the other apps, written for this app in its own language. Nothing listens until the person turns it on. |
| Apps panel and status icon | M | The same small icon and panel as every other app, with the same words. |
| Open in Media Player | S | Other apps can hand it a file with no link, the way *Open With* works. RT Audio Studio can offer *Open in RT Media Player* on its clips and finished audiobooks, so the owner can hear how they sound. The button shows only when Media Player is installed; if it isn't, the file opens in whatever the system normally uses. No app needs another. 🙋 Idea from 9 December, a plan only: nothing is built until the owner says, and not before 1.0. Known limit to fix first: opening several files at once starts one window per file. |
| Link all on first launch | S | When an app finds other installed Recon Towers apps it isn't linked to, it asks once: "Link all of them?" Yes opens each one in turn, and the person clicks Link in that app: one yes never links everything silently. Linked apps stay linked through updates (to be checked). 🙋 Idea from 9 December, a plan only, shared across the apps and built once in `recon-core` (it needs apps to find each other when closed). |
| Subtitles from Audio Studio | S | If a transcript from RT Audio Studio is next to the audio, offer it as subtitles. Only if the file kind is one the player reads. |

**Test:** a linked app asks for a file and it plays; an unlinked app is refused; with the app off, no pipe or socket exists.

## v1.13 — Video discs

**1.13.0 (24 December)** holds one entry per disc drive. The video discs and USB drives below are not in it; they follow in a later version.

🛡️ Step zero found that DVD menus can't ship (that part is GPL) and Blu-ray reading can. For DVDs, their video files are played if a test shows it works (decision 12). Tested for real on the owner's Windows drive, which reads Blu-ray, with discs made at home.

| Feature | Size | Details |
|---|:-:|---|
| 🙋 DVD folders and images | L | The video files of a `VIDEO_TS` folder or `.iso` that isn't copy-protected, played as ordinary files. No DVD menus. To be tried first (decision 12). |
| 🙋 DVD in the drive | M | The same for an unprotected disc in the drive. |
| 🙋 Blu-ray folders, images and discs | L | An unprotected Blu-ray (a `BDMV` folder, an `.iso`, or the disc in the drive): the main movie, chapters, audio and subtitle tracks. Blu-ray menus written in Java are not played and aren't promised. A Blu-ray that is only a data disc of ordinary files already plays from v1.0, with no disc code. |
| Shop-bought discs say why | S | Opening a copy-protected DVD or Blu-ray shows a plain message that says it is protected and isn't supported, never a blank screen. |
| Video CD | S | VCD and SVCD. |
| ✅ One entry per disc drive (1.13.0) | M | In place of the single *Audio CD* entry: "CD drive", "DVD drive" or "Blu-ray drive" for each one the computer has, named after the disc when that is known, and nothing when there is no drive. Windows, Mac and Linux. ([#103](https://github.com/neogentrics/rt-media-player/issues/103)) |
| 🙋 USB drives | M | A plugged-in drive appears in the sidebar while it is there, and its music and videos play from it. Music can also be added to a folder on the drive, removed from it and kept in step with it, for use in a vehicle. Files are copied as they are, with no format conversion, so a vehicle that can't play a type still won't. The player asks before it removes anything from the drive. ([#104](https://github.com/neogentrics/rt-media-player/issues/104)) |

🙋 **Plan, 9 December (owner's decision on GPL): DVD menus written by us.** The DVD menu libraries are GPL, and the owner chose to stay proprietary, so the plan is our own menu code, written clean-room from the public DVD-Video format description and never from GPL code. A plan only: nothing is built, and the first try of v1.13 stays the video files without menus. Opening copy-protected discs stays out, for legal reasons as well as licence ones.

Commercial DVDs and Blu-rays need a copy-protection key and legal advice, and aren't planned (decision 3). Being able to read a Blu-ray in the drive doesn't change that.

**Test:** a home-made DVD folder made by the tests; its video files play and the subtitle switch works on all three systems. On the owner's Windows PC: an unprotected Blu-ray he made plays with chapters and subtitle choice, and a shop-bought disc is refused with the plain message. Blu-ray on Mac and Linux is untested.

## v1.14 — USB drives

**1.14.0 (24 December)**, the first part of [#104](https://github.com/neogentrics/rt-media-player/issues/104): a plugged-in stick or card has its own entry in the side bar, and its music and videos play from it. Tried with a made-up drive, not a real one. Still to come: adding music to the drive, removing it and keeping it in step, which asks before it removes anything.

## v1.15 — Shared theme

**1.15.0 (24 December).** Light, dark or automatic is its own choice, the colours are 14 families each with both, and the looks are drawn as recon-theme 0.12.0 draws them. Not drawn: the glow behind words that the web version has in Neon Glow and Retro CRT.

## v1.16 — Support button

**1.16.0 (24 December).** A **Support us on Patreon** button in About, as every Recon Towers app is getting. It opens the page in your browser. ([#117](https://github.com/neogentrics/rt-media-player/issues/117))

**1.16.1 (25 December).** The play queue starts empty ([#128](https://github.com/neogentrics/rt-media-player/issues/128)), mute counts from the first moment of a song ([#124](https://github.com/neogentrics/rt-media-player/issues/124)), a DVD, Blu-ray or data disc is named for what it is ([#123](https://github.com/neogentrics/rt-media-player/issues/123)), any disc can be ejected ([#122](https://github.com/neogentrics/rt-media-player/issues/122)) and pop-up windows show the look's texture ([#119](https://github.com/neogentrics/rt-media-player/issues/119)).

## v1.17 — DVDs play

**1.17.0 (25 December).** An unprotected DVD plays from its drive in one press: the main video as one piece, with its chapters and sound languages, and the disc's other videos listed. The player reads the disc's own index itself. A protected disc gets a "can't play" message. The disc's menu, DVD folders and images, and Blu-rays are not in it. ([#126](https://github.com/neogentrics/rt-media-player/issues/126))

## v1.18 — Visualiser colours

**Built 28 December, not yet published.** The visualiser is drawn in several colours, or the theme's one; on the Now playing page of the Library layout the song's name leaves it to the drawing, and elsewhere words over it sit on a dark plate. It also takes the shared theme 0.14.1. ([#125](https://github.com/neogentrics/rt-media-player/issues/125))

## v1.19 — DVD menus

**Built 28 December, not yet published.** An unprotected DVD plays with its own opening, menus and buttons, with the mouse or the keys, and starts by itself when put in. The player reads and runs the disc's instructions itself, with no DVD library. Tried only with small DVDs made for testing. Not yet in it: angle choice, the disc's own "you can't skip this" rules, buttons that appear over the film itself, and menus on the video track of a disc image or folder. ([#126](https://github.com/neogentrics/rt-media-player/issues/126))

## v1.20 — Copying CDs

🛡️ Copying your own Audio CDs to files. The code that reads raw sectors is different on each system and can't use the common free CD libraries, which are GPL. 🙋 **Plan, 9 December:** our own raw-sector reading, as planned. The owner chose to stay proprietary, so no GPL ripping code is read, ported or pasted.

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Copy to FLAC, WAV or ALAC | L | One folder per album, names from the tags, with a `.cue` sheet. |
| 🙋 Checked copies | M | Compares each track with the AccurateRip database, when the person has allowed that lookup. |
| 🙋 Gentle on bad discs | L | Retries, slower reading, and a plain report of which parts couldn't be read. It never pretends a bad copy is good. |

**Test:** a real disc copied twice on each system gives identical files; a scratched disc finishes with a report instead of freezing.

## v1.21 — Tracker and game music

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Tracker music | M | `.mod`, `.xm`, `.s3m` and `.it`, with channel muting. |
| 🙋 Game music | M | NES, SNES and similar sound files. |
| 🙋 MIDI with a soundfont | M | `.mid` played through a SoundFont the person chooses. |

C64 `.sid` files wait on a player of our own (see Later).

**Test:** a short made-up module of each kind plays to the end and the length matches.

## v1.22 — Watched folders and album information

Asked for in [#95](https://github.com/neogentrics/rt-media-player/issues/95), [#99](https://github.com/neogentrics/rt-media-player/issues/99) and [#100](https://github.com/neogentrics/rt-media-player/issues/100).

| Feature | Size | Details |
|---|:-:|---|
| 🙋 Watched folders | M | New music and videos in the chosen folders appear in the library without doing anything, while the player runs. Videos are only listed and played: nothing is looked up for them. |
| 🙋 A Library page | M | A *Library* entry beside Home that shows everything together. Music, Videos and the other entries stay. |
| 🙋 Right-click in the library | S | Import files, or add a folder to watch, from the empty library or among the songs. |
| 🙋 Album information | L | Looks each album up online and keeps the cover and names on this computer: beside the music, or in a data folder chosen at first start. Suggested: off until turned on. The music files are not rewritten. Which service to use is still to be chosen, and its terms checked first. |
| 🙋 Disc information | M | An inserted CD is looked up by itself, so its names are there before it is copied. An inserted DVD or Blu-ray is looked up as a film or a TV show (the owner was thinking aloud here). Which database is still to be chosen. |

**Test:** copy a made-up file into a watched folder and see it listed; turn the lookup on against a stand-in service and see what it saved, and that nothing is sent while it is off.

## v1.23 — More visualisers

Asked for in [#98](https://github.com/neogentrics/rt-media-player/issues/98).

| Feature | Size | Details |
|---|:-:|---|
| 🙋 More styles | M | More to pick from than Bars, Scope and Flow, each with a moving preview. All drawn by the player itself. |

**Test:** every style draws from a made-up sound, moves in the preview and stays still in calm mode.

## Later — only if needed

Ideas with no date. The reason each one waits is stated.

| Feature | Size | Details |
|---|:-:|---|
| Disc images and 1:1 backups | L | Making an `.iso` of a data disc or an unprotected DVD, with a checksum. Needs v1.20's disc-reading code first. |
| Scratched-disc recovery | L | Research first: reading slower and backwards helps on some drives and does nothing on others. |
| Commercial DVDs and Blu-ray | L | Needs copy-protection keys (AACS for Blu-ray, and BD+ on some) and legal advice in each country (decision 3). Not planned, even with a drive that reads them. |
| Copying Blu-rays | L | Not planned. The disc-reading code in v1.17 is for Audio CDs. |
| C64 `.sid` | M | The common player is GPL, so it can't be built in. 🙋 **Plan, 9 December:** write our own, clean-room, from the public `.sid` file and 6502/SID chip descriptions, never from GPL code. A plan only; nothing is built. |
| Interactive Flash `.swf` | L | Flash is gone and an old file is a risky thing to run. Probably never. |
| Rare video | M | DivX menus, Bink, RealMedia and the rest: whatever the player engine plays is a bonus, and a list says which. Nothing is promised. |
| Podcast feeds | L | Subscribing and downloading shows. A new kind of feature with its own network and privacy questions. |
| Add-ons from outside | L | Third-party visualisers, effects and tag lookups. Code from outside runs inside the app, so this waits for a plan to keep it contained (decision 7). |
| Play to another device | L | Casting to a TV or speaker. |

## Ongoing — Polish & distribution

| Feature | Size | Details |
|---|:-:|---|
| Keep the notices current | S | Check every library's licence at every release and update `THIRD_PARTY_NOTICES.md`. |
| Format list | S | Keep the published list of tried formats honest: tried, works, fails. |
| Accessibility | M | Everything by keyboard, with screen reader support. |
| Signing | M | Windows and Mac signing so the system stops warning people, when the owner has the certificates. |
