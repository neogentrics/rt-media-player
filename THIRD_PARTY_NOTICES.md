# Third-party notices

RT Media Player uses open-source parts, each under its own licence. This page lists them. It is kept up to date at every release, and each licence is read from the package itself when the part is added (see [CONTRIBUTING.md](CONTRIBUTING.md)).

Nothing has been released yet. This is what the Windows installer holds. The licence texts are in the `licenses` folder of every copy. Each was read from the package itself; where a package carries no text, it was read from the project's own source for the version used, and the file says where.

| Part | What it is used for | Licence | Text in `licenses` |
|---|---|---|---|
| [.NET runtime](https://github.com/dotnet/runtime) 10, bundled | Running the app | MIT, except the two files named below | `dotnet-LICENSE.txt`, `dotnet-THIRD-PARTY-NOTICES.txt` |
| [Avalonia](https://avaloniaui.net/) (and its desktop, Fluent theme and font packages) | The windows and controls | MIT | `avalonia.txt` |
| [Inter](https://rsms.me/inter/) (through Avalonia's font package) | The default font | SIL Open Font Licence 1.1 | `inter-font.txt` |
| The shared typefaces from [recon-theme](https://github.com/neogentrics/recon-theme) v0.7.1: [Atkinson Hyperlegible Next](https://github.com/googlefonts/atkinson-hyperlegible-next), [Lexend](https://github.com/googlefonts/lexend), [OpenDyslexic](https://opendyslexic.org/) (its name is reserved by its licence, so its files are shipped unchanged), [Inter](https://rsms.me/inter/) (the current version, static Regular and Bold), [Literata](https://github.com/googlefonts/literata) and [JetBrains Mono](https://www.jetbrains.com/lp/mono/) | The typeface choice in Settings (static Regular and Bold files) | SIL Open Font Licence 1.1 | `fonts/<family>/LICENSE.txt` |
| [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) | How the app's code is organised | MIT | `communitytoolkit-mvvm.txt` |
| [LibVLCSharp](https://github.com/videolan/libvlcsharp) | The .NET wrapper for the player engine | LGPL 2.1 or later | `LGPL-2.1.txt` |
| [LibVLC](https://www.videolan.org/vlc/libvlc.html) 3.0.24, a trimmed set from `VideoLAN.LibVLC.Windows` | Playing sound and video | LGPL 2.1 or later | `LGPL-2.1.txt` |
| The libraries inside that engine, listed in [the player engine](docs/player-engine.md) | Reading and decoding, and the secure part of web addresses (GnuTLS, with Nettle and GMP under the LGPL 3) | LGPL, BSD, MIT, ISC, zlib, FreeType and IJG licences | `engine-libraries.txt`, `LGPL-2.1.txt`, `LGPL-3.0.txt` |
| [TagLibSharp](https://github.com/mono/taglib-sharp) | Titles, artists, albums and covers | LGPL 2.1 | `LGPL-2.1.txt` |
| [Velopack](https://velopack.io/) | The installer and updates | MIT | `velopack.txt` |
| The Rust parts inside Velopack's installer and updater, and Microsoft's WebView2 loader | The installer and updates | MIT, Apache 2.0, BSD, ISC, zlib, Unicode and CDLA licences | `velopack-rust-parts.txt` |
| [LibVLC](https://www.videolan.org/vlc/libvlc.html) on Mac (3.0.24, a listed set from VideoLAN's build) and Linux (3.0.21, built without GPL parts), with [FFmpeg](https://ffmpeg.org/) and the libraries they need: [what is in each](docs/player-engine.md) | Playing sound and video on Mac and Linux | LGPL 2.1 or later, and the permissive licences of the libraries | `LGPL-2.1.txt`, `engine-libraries.txt`, and `licenses/engine/` in the download |
| [SkiaSharp](https://github.com/mono/SkiaSharp) and the [Skia](https://skia.org/) engine inside it | Drawing | MIT (wrapper), BSD 3-Clause (Skia) | `skiasharp-harfbuzzsharp.txt` |
| [HarfBuzzSharp](https://github.com/mono/SkiaSharp) and [HarfBuzz](https://harfbuzz.github.io/) | Laying out text | MIT | `skiasharp-harfbuzzsharp.txt` |
| [ANGLE](https://chromium.googlesource.com/angle/angle) | Graphics on Windows | BSD 3-Clause | `angle.txt` |
| [MicroCom](https://github.com/kekekeks/MicroCom) | Talking to Windows | MIT | `microcom.txt` |
| [Tmds.DBus.Protocol](https://github.com/tmds/Tmds.DBus) | Talking to Linux (comes along unused on Windows) | MIT | `tmds-dbus.txt` |

**Two .NET files are not MIT.** Microsoft licenses `coreclr.dll` and `Microsoft.DiaSymReader.Native.amd64.dll`, as built for Windows, under the [.NET Library License](https://dotnet.microsoft.com/dotnet_library_license.htm), as [Microsoft explains](https://github.com/dotnet/core/blob/main/license-information-windows.md).

## Parts planned, not yet in the code

| Part | For | Licence, as the project states it |
|---|---|---|
| libbluray (in the engine, left out until needed) | Unprotected Blu-ray discs | LGPL 2.1 |
| libopenmpt | Tracker music | BSD |
| Game_Music_Emu and FluidSynth | Game music and MIDI | LGPL 2.1 |
| Microsoft.Data.Sqlite | The library database | MIT |

## Credits the engine's libraries ask for

Portions of this software are copyright The FreeType Project. This software is based in part on the work of the Independent JPEG Group.

## LGPL parts

An LGPL part is shipped as its own separate file that you can replace, never merged into the app's own program, and its licence text goes with every release. The engine is in the `libvlc` folder beside the app on Windows and the `vlc` folder on Mac and Linux, the wrapper is `LibVLCSharp.dll` and the tag reader is `TagLibSharp.dll`.

This page is not legal advice. Legal advice is planned before 1.0. There are no Mac or Linux downloads, and their parts have not been checked.
