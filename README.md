<div align="center">

<a href="ROADMAP.md"><img src="docs/brand/banner.png" width="100%" alt="RT Media Player by the Recon Towers Dev Department. Music, video and discs, your way."></a>

<br>

[![Build](https://img.shields.io/github/actions/workflow/status/neogentrics/rt-media-player/build.yml?branch=main&style=for-the-badge&label=build&labelColor=150e22)](https://github.com/neogentrics/rt-media-player/actions/workflows/build.yml)
[![Status](https://img.shields.io/badge/status-1.0-9b1c31?style=for-the-badge&labelColor=150e22)](ROADMAP.md)
[![Platforms](https://img.shields.io/badge/windows%20%7C%20macOS%20%7C%20linux-b79cff?style=for-the-badge&labelColor=150e22)](ROADMAP.md)
[![Price](https://img.shields.io/badge/price-free-f2b417?style=for-the-badge&labelColor=150e22)](LICENSE)

**[What it looks like](#what-it-looks-like)** &nbsp;·&nbsp; **[What it will do](#what-it-will-do)** &nbsp;·&nbsp; **[What's next](#whats-next)** &nbsp;·&nbsp; **[Roadmap](ROADMAP.md)** &nbsp;·&nbsp; **[What's new](CHANGELOG.md)** &nbsp;·&nbsp; **[Get help](SUPPORT.md)**

</div>

<br>

Play your music and video on your own computer, in a window you can set up your own way (themes, looks and layouts). You won't need
an account, and nothing is sent anywhere unless you ask.

RT Media Player is a **Recon**-branded extra app from the Recon Towers Dev Department. It stands on its own. It isn't part
of the writing and publishing apps (RT Markdown Reader, RT Story Tracker, RT Author Desk, RT Press and RT Audio Studio), but
it is a good place to *listen* to what they make, such as an audiobook from RT Audio Studio.

> **Status: 1.0.0 was the first official release; the newest is on the releases page. Windows is complete. Mac (Apple silicon and Intel) and Linux carry their own player engine, so nothing else needs installing; nobody has tried them on a real machine yet.**
> Get it from the [releases page](https://github.com/neogentrics/rt-media-player/releases). It plays sound and video with a
> queue, subtitles, covers and names, the shared themes, and a Windows installer that updates itself. The rest of the
> [plan](ROADMAP.md) is still to come, and nothing here is a promise of a date.
>
> **Renamed.** This app used to be called Recon Media Player. It is now **RT Media Player**, in the RT Essentials family.
> If you already have an alpha or the old name, it updates itself in place and keeps its folder. New downloads install to the RT Media Player folder.
> Both work. Your queue and settings are shared, and nothing is lost.
>
> | Where it lives on Windows | |
> |---|---|
> | New downloads | `%LocalAppData%\ReconTowers.RTMediaPlayer` |
> | An alpha you already had (updated in place) | `%LocalAppData%\ReconTowers.ReconMediaPlayer` |
> | Queue and settings, for both | `%AppData%\ReconMediaPlayer` |

### What it looks like

| | |
|:---:|:---:|
| <a href="docs/screenshots/library.png"><img src="docs/screenshots/library.png" alt="The Library layout: a menu bar, the cover and name of the song playing, and a table of songs"></a><br>Library, the layout it starts with | <a href="docs/screenshots/classic.png"><img src="docs/screenshots/classic.png" alt="The Classic layout: a large cover in the middle and the playlist on the right"></a><br>Classic, in the Dark theme |
| <a href="docs/screenshots/video.png"><img src="docs/screenshots/video.png" alt="A video of a boat at night with subtitles across the bottom"></a><br>Video with subtitles | <a href="docs/screenshots/theme.png"><img src="docs/screenshots/theme.png" alt="The Library layout in the Sepia theme with the Crystal look"></a><br>Sepia theme, Crystal look |
| <a href="docs/screenshots/compact.png"><img src="docs/screenshots/compact.png" width="60%" alt="The Compact layout: a small tall window with the cover, the time, the controls and the playlist"></a><br>Compact, in the Dark theme | |

The album and the film are invented, and made by [a script](scripts/make-screenshot-media.sh). The pictures were taken on Windows, with version 1.0.0.

### What it will do

These are the plans, in the order they are planned. The first three are built; the others are not.

- **Play it.** Music and video, a queue, subtitles, the covers and names from your files. Hardware video decoding (not in the
  alpha), and a published list of the formats that were tried.
- **Your library and playlists.** The folders you choose, searchable, with M3U, PLS, XSPF and WPL playlists.
- **Audiobooks.** Pick up where you stopped, jump by chapter, bookmarks, a sleep timer. Cue sheets open as one album.
- **Audio CDs and, later, DVDs and Blu-ray you made yourself.** Shop-bought copy-protected discs are not planned.
- **Skins.** Custom windows in any shape, as `.reconskin` files that are pictures and a layout, never code.
- **Sound and sights.** A ten-band equaliser, gapless playback, even volume and visualisers.
- **Copying your own Audio CDs** to FLAC, WAV or ALAC.

On Windows, Mac and Linux, with the shared Recon Towers themes and looks.

### What's next

1.11.0 added audio CDs (not yet tried with a real disc on any system), an equaliser, even volume, skins, a mini-player and a visualiser. 1.12.0 added one window for opened files, linking with the other Recon Towers apps and transcripts for recordings. Gapless playback and crossfade come after. Everything is in the [roadmap](ROADMAP.md).

| | |
|---|---|
| [Roadmap](ROADMAP.md) | Every release, what is in it, and what is left for later |
| [Design note](docs/design-note.md) | The main technical choices, with the options and the reasons |
| [Decisions](docs/decisions.md) | The questions the plan needed answered, and the owner's answers |
| [Specification](MEDIA_PLAYER_SPECIFICATION.md) | The original idea, from before the plan |

## Running it from the code

For people working on the code. You need the .NET 10 SDK. From the repository folder, run `run-player.bat` on Windows, or:

```
dotnet run --project src/ReconMediaPlayer.App/ReconMediaPlayer.App.csproj
```

It plays sound and video files. A build from the code on Mac or Linux uses an installed VLC (on Ubuntu: `libvlc5` and `vlc-plugin-base`; the tests also want `libvlc-dev`); released downloads carry their own engine, and on Windows the build does too.

## Help, security and licence

- Something wrong, or an idea: use an [issue form](https://github.com/neogentrics/rt-media-player/issues/new/choose). The forms have places for screenshots.
- A security problem goes privately, as [SECURITY.md](SECURITY.md) says. A media player opens files from many places, so a file that crashes it counts.
- [Contributing](CONTRIBUTING.md): the source is public, but code contributions are by invitation only.
- [Third-party notices](THIRD_PARTY_NOTICES.md): the open-source parts used, and their licences.
- Free to use, and proprietary: see the [licence](LICENSE).
