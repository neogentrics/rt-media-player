# Changelog

All notable changes to RT Media Player (called Recon Media Player until 0.1.0-alpha.4) are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [1.19.0] - 2026-12-28

### In short

- **A DVD now plays with its own menus**, as in a DVD player: its opening first, then its menus and buttons.
- Point and click on a menu, or use the arrow keys and Enter. **Disc menu** (the D key) goes to the menu and back.
- A DVD starts by itself when you put it in and nothing else is playing. Preferences can turn that off.
- **Play the main video** still goes straight to the film.

### Added
- DVD menus: the disc's opening, menus, buttons and scene choices work the way the disc says, with the mouse or the arrow keys and Enter. ([#126](https://github.com/neogentrics/rt-media-player/issues/126))
- **Disc menu**, on the D key and in the File menu, goes to the menu while the film plays and back to the same place.
- **Play the main video**, on the disc's page, goes past the menus.
- **Start a DVD when it is put in**, in Preferences (on). The disc is added to the play queue; nothing in it is removed.

### Changed
- **Play the DVD** plays a disc that has menus from its start. A disc without menus plays its main video, as before.

## [1.18.0] - 2026-12-28

### In short

- The visualiser is drawn in several colours. **Visualiser colours** can set it back to the theme's one colour.
- In the Library layout, the Now playing page is left to the visualiser: the song's name is in the bar below.
- Where words still lie over the drawing, they sit on a dark plate, so they are easy to read.
- Each colour theme now has one colour on its bars.

### Added
- **Visualiser colours:** several colours, or match the theme, from the View menu, Preferences or the visualiser's own window. A skin keeps the colour it was made with. ([#125](https://github.com/neogentrics/rt-media-player/issues/125))

### Changed
- While the visualiser moves on the Now playing page in the Library layout, the song's name is not drawn over it. ([#125](https://github.com/neogentrics/rt-media-player/issues/125))
- The shared theme (recon-theme 0.14.1): one colour on each theme's bars, and Storm dark is a plain grey.

### Fixed
- The smaller line under the song's name could be hard to read over the moving visualiser in some themes.

## [1.17.0] - 2026-12-25

### In short

- DVDs play: put one in, open its drive and press Play the DVD.
- The video's parts play as one, with its own clock, chapters and the disc's sound languages.
- A copy-protected DVD gets an ordinary "can't play" message. The player does not undo copy protection.
- The disc's own menu is not shown yet.

### Added
- **DVDs from the drive:** the drive's page shows the disc's name, plays the main video with one press and lists the disc's other videos. The player reads the disc's own index to join the video's parts into one, keep the time and find the chapters and the languages of its sound tracks and subtitles. No DVD library is used. ([#126](https://github.com/neogentrics/rt-media-player/issues/126))

## [1.16.1] - 2026-12-24

### In short

- The play queue now starts empty. Saved playlists are kept.
- Mute and the volume now count from the first moment of a song.
- A DVD, Blu-ray or data disc is named for what it is, and any disc can be ejected.
- About, Theme, Preferences and the other windows show the look's texture.

### Fixed
- **Play queue:** it came back every time the player started. It is now empty at each start, including a queue saved by an earlier version. Saved playlists, settings, Recent and your place in audiobooks are kept, and closing still asks about a playlist you built and never saved. ([#128](https://github.com/neogentrics/rt-media-player/issues/128))
- **Mute:** pressing mute, or starting the player muted, could be let go by for a moment as a song started. ([#124](https://github.com/neogentrics/rt-media-player/issues/124))
- **Discs:** a DVD or Blu-ray was reported as "No Audio CD in the drive". The drive's page now shows the disc's own name and says what kind it is, and "No disc in the drive" is only for an empty drive. ([#123](https://github.com/neogentrics/rt-media-player/issues/123))
- **Eject:** there was no way to eject a disc that was not an Audio CD. There is now a button beside each drive in the side bar, the button on its page and File, Eject the disc. ([#122](https://github.com/neogentrics/rt-media-player/issues/122))
- **Looks:** About, Theme, Preferences and the other windows took a look's colours but not its texture. The texture is weakened where it would make words hard to read. ([#119](https://github.com/neogentrics/rt-media-player/issues/119))

## [1.16.0] - 2026-12-24

### In short

- Help, About now has a Support us on Patreon button.

### Added
- **About:** a **Support us on Patreon** button. It opens our Patreon page in your web browser, and only when you press it. Nothing is locked behind it and there are no reminders. ([#117](https://github.com/neogentrics/rt-media-player/issues/117))

## [1.15.0] - 2026-12-24

### In short

- New colour choices: light, dark or automatic, then a colour family. The looks are redrawn to match the other Recon Towers apps.

### Changed
- **Theme:** light or dark is now its own choice, and each of the 14 colour families has a light and a dark version. A theme that was taken out is replaced by the nearest one, and you are told once.
- **Looks:** Metallic, Holographic, Neon Glow, Retro CRT, Carbon Fibre and Matte are drawn again, and corners go with the look. Now shared with the other Recon Towers apps (recon-theme 0.12.0).
- **Buttons** that are switched off are flat and faint, with the mark still readable.

## [1.14.0] - 2026-12-24

### In short

- A plugged-in USB stick or memory card has its own entry in the side bar, to play what is on it.

### Added
- **USB drives:** each plugged-in stick or card gets its own entry in the Library side bar while it is there. Its page lists the music and videos on it by file name, to play, search or add to a playlist. Nothing on the drive is changed. ([#104](https://github.com/neogentrics/rt-media-player/issues/104), first part)

## [1.13.1] - 2026-12-24

### In short

- On Linux, sound drops out much less often just after changing tracks.

### Fixed
- **Linux:** half a second of sound was often lost just after changing tracks. The player's engine is now VLC 3.0.23 with a better resampler (SpeexDSP, BSD licence). It happens less often; it is not gone.

## [1.13.0] - 2026-12-24

### In short

- The side bar shows one entry for each disc drive, named for what it can read, or for the disc in it.
- A computer with no disc drive has no disc entry.

### Changed
- The single **Audio CD** entry is now one entry for each drive: *CD drive*, *DVD drive* or *Blu-ray drive*, and the disc's name when it has one. Choosing one shows what is in that drive. With two or more drives, each can be played. ([#103](https://github.com/neogentrics/rt-media-player/issues/103))
- On a Mac the entry is there only while a CD is in, and reads *CD drive*.

## [1.12.2] - 2026-12-24

### In short

- Play is green, Pause orange and Stop red, the same as in the other Recon Towers apps.
- Theme and Preferences are plain buttons, and Accessibility has colour-safe buttons.

### Changed
- The play, pause and stop buttons, the Theme and Preferences buttons and the cross on a note take the shared Recon Towers button colours. The flat theme is unchanged.

### Added
- **Colour-safe buttons** in Preferences, Accessibility.

## [1.12.1] - 2026-12-24

### In short

- Settings is now Preferences, sorted into sections, with a gear button in the top bar.
- Preferences, About, Theme and Help take their size from the player and grow with it.
- The colour themes colour the big screen, and Sapphire is Crystal's blue version.

### Fixed

- Pop-up windows opened small and at fixed sizes (#105, #107).
- About was misaligned and cut off (#106).
- Esc did not close Preferences (and could miss Help or About) until something in it had been clicked, and the player's keys did nothing after a pop-up closed.
- After clicking a button, Space paused and also pressed that button again.
- "You have the newest version" and other notes stayed on the screen. A note now goes after eight seconds or with its cross, and an update check from Preferences answers inside Preferences (#108).
- The colour themes looked alike, and Sapphire was listed as a look of its own (#109).

## [1.12.0]

Not published on its own: these changes came out in 1.12.1.

### In short
- **One window.** Files opened while the player is running open in it.
- **Linked apps.** Other Recon Towers apps can link with the player, after you say yes. Off until you turn it on.
- **Recon Towers apps.** The new icon at the top right shows what is on this computer.
- **Transcripts.** A `.srt` or `.vtt` file next to a recording shows its words as it plays.
- **Visualiser in the main window.** It moves behind the title while music plays. View menu turns it off.
- **Play controls.** A Stop button in every layout, a different colour while playing, and buttons that answer the pointer.

### Added
- **Linked apps** (off until you turn it on in Settings): other Recon Towers apps on this computer can link with the player, after you say yes, and ask it to play a file.
- **Transcripts:** a `.srt` or `.vtt` file beside a sound file shows its lines as it plays. **V** hides them.
- **The visualiser plays in the main window** behind the title while a sound file plays, with a choice of style in the View menu and in Settings.
- **Recon Towers apps**, the icon at the top right and in the Tools menu: which apps are on this computer and whether each is linked.

### Changed
- **One window:** files opened while the player is running open in it. Several chosen together all go into the queue.
- On a Mac the player is offered under Open With.

### Fixed
- The tooltip of the playing entry is readable.

## [1.11.0]

### In short
- **Visualiser.** Bars, a scope or flowing rings that move with your music. View menu.
- **Calm mode** stops the movement.
- **Audio CDs, since 1.7.0.** Put a disc in to see and play its tracks. Not yet tried with a real disc.
- **Equaliser and even volume, since 1.7.0.** In the Play menu and in Settings.
- **Skins and a mini-player, since 1.7.0.** Settings or the View menu; Ctrl+M for the small one.

### Added
- **Visualiser window:** three styles, in the theme's colour. It reads the file a second time, unheard; what you hear is not changed.
- A skin can place a visualiser; Classic has one in its display.
- **Calm mode**, on by itself where Windows shows no animation effects.

## [1.10.0]

### In short
- **Skins.** Give the player another window: Modern, a silver Classic deck, or one you add.
- **Mini-player.** A small strip that stays on top. Ctrl+M.

### Added
- **Skins:** `.reconskin` files, which are pictures and a layout and never code. Modern and Classic come with the player. Esc brings the plain window back.
- **Mini-player:** a small always-on-top window with the title, the place and the main buttons.
- A guide to making your own skin, in the Help Center.

## [1.9.0]

### In short
- **Equaliser.** Ten bands and ready-made settings, for everything or for one file.
- **Even volume.** Quiet and loud files can play at about the same loudness.

### Added
- **Equaliser:** a preamp and ten bands, with ready-made settings, for every file or only the one playing.
- **Even volume:** uses a file's ReplayGain tags, per track or per album, and can measure the folders of files that have none. Your files are not changed.

### Fixed
- The chosen audio output device is kept when the graphics-card or subtitle settings change.

## [1.8.0]

### In short
- **Audio CDs.** Put a disc in to see its tracks, play them and eject it.
- **Discs seen before.** Their names are remembered, and nothing is looked up online.
- **What's new.** After an update this window says what changed.

### Added
- **What's new** opens once after an update, and from Help or About.
- **Audio CDs:** a disc put in the drive is listed with its tracks, played and ejected, with the names the disc itself carries.
- Files on a disc that also has tracks are listed with it.
- **Discs seen before** are remembered with their names. Nothing is looked up online.

## [1.7.0]

### Added
- **Chapters:** the chapters inside `.m4b` and other files are listed and jumped between. Next and Previous go by chapter.
- **Folders of numbered files** can be listened to as one book, which carries on where you left it.
- **Long files remember their place**, even after the app is closed.
- **Bookmarks** with a note of your own.
- **Sleep timer:** 15, 30 or 60 minutes, or the end of the chapter, fading out.
- **Back 15 and ahead 30 seconds** (J and L), and speeds up to 3 times.
- **Cue sheets** (`.cue`) open as one album with its tracks.

### Changed
- Files in an opened folder are ordered as people count: 2 before 10.

## [1.6.0]

### Added
- **Smart lists:** Recently added, Most played, Never played, and one for each genre.
- **PLS, XSPF and WPL playlists** open, import, save and export. A queue opened from one is never written back over it without you choosing to.

## [1.5.0]

### Added
- **A library.** Add the folders that hold your music and videos; browse songs, albums and artists with covers, sort and narrow by genre, Shuffle and play, and a video page (#78).
- **Home** with what you played lately, which can be cleared or turned off, and a search over everything.
- **Playlists** of your own, apart from the play queue: make, rename, add to, import, export and delete.
- **A Theme button** with colours, looks and typefaces as cards (#77).
- Settings in sections, with a choice of audio output device, playback choices, the library folders and, on Windows, a way to the file type settings.

### Changed
- What was called the playlist beside the screen is now the **play queue**.
- The Help Center has divider lines, and a new guide on the library.

## [1.4.1] - 2026-12-23

### Added
- **Closing never loses a playlist.** A changed playlist is saved to its file when the app closes, when something else is opened, and before restarting to update. One that was never a file asks where, and nothing closes until it is saved or cancelled. A file changed outside the app is not written over.

### Fixed
- Muting puts the volume slider at zero and unmuting puts it back (#75). Moving the slider up, or a volume key, unmutes.
- The playlist row under the pointer is readable in every theme (#76).
- In the Library, Q brings up the Playlist page, and the side bar shows it (#76).
- Coming back from the Compact layout keeps a maximized window maximized.
- The Save the playlist box can't write over a sound or video file.

## [1.4.0] - 2026-12-23

### Added
- **The player engine ships inside the Mac and Linux builds**, as it does on Windows, so VLC is never installed separately. Only LGPL and similarly licensed parts are included: Linux builds it from source (`scripts/build-engine-linux.sh`), Mac takes a listed set from a pinned VLC download (`scripts/build-engine-mac.sh`).
- **Linux `.deb`, `.rpm` and `.tar.gz`** beside the AppImage. They say when a newer version is out.
- **A check of the system.** The Windows installer refuses anything older than Windows 10 22H2; a fresh copy on Windows Server says it isn't supported; a Mac needs macOS 14. Someone already using it on an unsupported Windows keeps their version and is offered no updates.
- `--check-engine <file>` plays a file without a window, for the release checks.

### Changed
- The window that asked for VLC now says the player's own engine could not start.
- CI and the release prove each Mac and Linux download on a system without VLC by playing a test video; the `.deb` and `.rpm` on clean Ubuntu and Fedora.

## [1.3.0] - 2026-12-23

### Added
- **Installers for Mac and Linux.** A `.pkg` and a portable `.zip` for Apple silicon and for Intel, and an AppImage for Linux that adds itself to the applications menu.
- **Updates on Mac and Linux**, the same way as on Windows. Each has its own feed (`releases.osx-arm64.json`, `releases.osx-x64.json`, `releases.linux.json`).
- Without VLC, the Mac and Linux app opens a window that says what to install.

### Changed
- The Mac zip and the Linux `tar.gz` of earlier versions are replaced. Those copies can't update themselves: install the new one once.
- CI and the release install an old build, open it, update it in place, open it again and check the no-VLC window, on both kinds of Mac and on Linux.

## [1.2.0] - 2026-12-23

### Added
- **A download for Intel Macs**, `RTMediaPlayer-<version>-macos-x64.zip`, next to the Apple silicon one. Each is built and opened on its own kind of Mac (macOS runners `macos-latest` and `macos-15-intel`) before a release goes out.

## [1.1.0] - 2026-12-23

### Added
- **Typefaces.** Settings, Typeface (and the View menu and the command list) picks the player's own typeface or one of six shared ones from recon-theme v0.7.1: Atkinson Hyperlegible Next, Lexend, OpenDyslexic, Inter, Literata and JetBrains Mono. They are the static Regular and Bold files, embedded in the app; the licences travel with every copy. The choice is kept and changes every window at once.

## [1.0.0] - 2026-12-22

The first official release: Windows complete (installer, updates, Help Center, languages, access, web address, crash-safe). Mac and Linux stay plain downloads; their installers and self-updating move to 1.1. Nothing changed since 0.1.0-alpha.6 except the version.

## [0.1.0-alpha.6] - 2026-12-22

### Added
- **Spanish, French and German.** Settings, Language picks one, or Automatic follows the computer; the words change at once. Every word the player shows is in one table (`words.tsv`), and the tests fail if a phrase lacks a language, a blank, or a menu key. The Help Center guides are still English only.
- **Access checks.** A test makes sure every button, slider, list and box has a name a screen reader can say, that Tab reaches them all, and that every word on screen is in the table. Contrast is now checked for the page's own words, a chosen row and the accent in every theme and look, and High Contrast is held to 7:1.
- **Help Center** (`F1`): a home page and nine searchable guides, with buttons that jump to the setting a guide explains. **Tutorial**: a hands-on tour with a practice sound, offered on the first start (and to anyone updating from an alpha), which can be skipped, picked up again and replayed from Help. **About**: the version, links to the website, the release notes, the issue forms and the source, the details to copy into a report, and the licence and notices. The Help menu is now in the same order as the other Recon apps.
- **Open a web address** (File menu, `Ctrl+L`): paste a link to a video, a sound or a radio stream and it plays. Only web addresses starting with http or https are played, and only when you ask: a playlist that names one still isn't opened, and nothing is fetched in the background. On Windows the engine now carries the web readers (HTTP, HTTPS and GnuTLS, all LGPL), which the first build of this had left out.
- **Hardware video decoding**, a switch in Settings (Video), the Tools menu and the command list. It is off until you turn it on: with it on, large videos take less of the processor, but on some computers the subtitles may not show. Turn it off again if a video stutters, shows no picture or no subtitles.

### Changed
- The quieter words in the playlist (numbers, artists, times) are smaller instead of faded, so they stay readable in every theme and look.

## [0.1.0-alpha.5] - 2026-12-19

### Changed
- **The app is now RT Media Player**, in the RT Essentials family, and lives at github.com/neogentrics/rt-media-player. Every name a person sees says so: the window, the installer, the Start menu, Open With, the list of installed apps, and the file names of the downloads.
- **Alphas you already have update in place and keep their folder** (`ReconTowers.ReconMediaPlayer`, the program file still `ReconMediaPlayer.exe`), and take the new name. **New downloads install to their own folder** (`ReconTowers.RTMediaPlayer`, `RTMediaPlayer.exe`). Both work side by side. The release makes two Windows packages from one build, and the installer test proves the update in place on Windows.
- Open With keeps its registered names, so an update in place never leaves a dead entry; uninstalling one install leaves the other's alone.
- The downloads for Mac and Linux are named `RTMediaPlayer-<version>-...`.
- **The installed file** for the other apps is now `installed/rt-media-player.json`, with the id `rt-media-player`.
- Updates are looked for at github.com/neogentrics/rt-media-player.
- Settings and the queue stay where they were (the `ReconMediaPlayer` folder in the app data), so nothing is lost.

## [0.1.0-alpha.4] - 2026-12-15

### Added
- **Sapphire, a fifth look**: Crystal in blue over any theme, with orange buttons and a blue chosen row.
- **Five more looks**, from the shared themes v0.6.0: Neon Glow, Matte, Retro CRT, Holographic and Carbon.
- **Mac and Linux downloads** (Apple silicon zip, 64-bit tar.gz), using the VLC already on the computer. When a newer version is out they offer the download page.
- **The portable Windows zip** has a `.sha256` beside it, and a portable copy says so in Settings.
- **The other Recon apps can find the player**, through the installed file in the App Link folder.

### Fixed
- **A file that can't be played** is named, and the queue carries on with the next one.

## [0.1.0-alpha.3] - 2026-12-09

### Added
- **Crystal, a fourth look** beside Solid, Metallic and Glass, from the shared themes v0.5.0: slanted facets of light over a bar cut across its middle, a bright edge and a cool glow, round buttons with a faceted rim and a play button in the accent. It works over every theme; High Contrast stays flat.

### Changed
- **Buttons that stand apart.** In every theme and look, buttons now take the shared colour from across the colour wheel, so they are easy to tell from the bar behind them. The play button keeps the accent.
- The shared themes are now pinned at v0.5.0.
- **The Library layout's bottom bar** has the cover, the play controls and the speed and volume controls on one line, with the seek bar under the play controls.

### Fixed
- **Song lengths.** A silent variable-rate MP3 with an "Info" header showed about half its real length in the song table. The app now reads the frame count.

## [0.1.0-alpha.2] - 2026-12-08

### Added
- **Licences.** The licence texts of the open-source parts travel with every copy, listed in `THIRD_PARTY_NOTICES.md`.

### Changed
- **Three layouts**, switched from the View menu or Settings without stopping what is playing: Library (the default, with the playlist as a table), Classic (the playlist beside the screen) and Compact (a small upright player).
- **A new look, with depth.** A menu bar (File, Play, View, Tools, Help) instead of a row of buttons, chrome bars, a recessed glass screen, raised round buttons and a glossy round play button, in every theme. High Contrast stays flat.
- The playlist shows each file's number, title and length, and how long the whole list is.
- Theme, look, subtitle look and update checking are together in a new Settings window.

### Fixed
- The window and the program file have the app's icon.

## [0.1.0-alpha.1] - 2026-12-08

The first alpha, released as a test build for Windows and since withdrawn, because it lacked some licence texts. Its release notes are in [`docs/release-notes/`](docs/release-notes/v0.1.0-alpha.1.md).

### Added
- **Playing.** Open a file or a folder, or drop one on the window: play, pause, stop, seek, volume, mute, speed from half to double, and full screen with the controls over the picture. The formats tried are listed in `docs/formats.md`.
- **A play queue.** Add files, folders and playlists, remove, move up and down, shuffle, repeat one or all, and save it as an M3U or M3U8 playlist. Saving a playlist you opened keeps it as it was. A file that can't play is skipped with a message. A playlist can't make the app reach out to the web, and one that names files on another computer asks before opening them.
- **Subtitles and tracks.** Choose the sound and subtitle track. Subtitle files next to a video (`.srt`, `.vtt`, `.ass`) load by themselves, others can be loaded or dropped on the window, and plain subtitles can be made larger or coloured.
- **Now playing.** The title, artist, album and cover from the file's tags, or the file name when it has none.
- **Remembering where you were.** Reopen it and the queue, the file and the second are back, waiting for Play. The window size, volume, shuffle, repeat and subtitle look come back too.
- **The keyboard runs it.** Space plays and pauses, the arrows seek and change the volume, F is full screen, M mutes, and Ctrl+K finds any command by name and shows its keys.
- **Themes.** The 26 shared Recon themes, with Auto following the system, and the Solid, Metallic and Glass looks.
- **Open With.** On Windows it adds itself to the "Open with" list for sound, video and playlist types, without becoming the default for any of them.
- **A Windows installer and updates.** The app finds and downloads new versions, shows one notice with Restart to update and Later, and installs when asked or when closed. Settings and the queue are kept. Checking can be turned off in Help.
- **Licences.** The licence texts of the open-source parts travel with every copy, listed in `THIRD_PARTY_NOTICES.md`.
- **The project itself.** An icon and a banner, a roadmap of small releases with a design note and the owner's decisions, third-party notices, automated tests that make their own sounds and pictures, and a release workflow that is started by hand.

### Changed
- The project builds on .NET 10.
- The unused starting code (plug-in contracts, skin loader, equaliser, disc and ripping stubs) is removed until the release that needs it.

## [0.1.0-alpha]

### Added
- The first skeleton: the solution, the app shell, the plugin contracts, and starting points for the core engine, the library and the skin loader. It was never released.
