# The player engine we ship: what is in it, and the licences

Checked 7 December 2026 for step zero, on the package `VideoLAN.LibVLC.Windows` 3.0.24 (64-bit), which holds VLC 3.0.24. This is not legal advice.

## The finding that matters

**The package labelled LGPL is not clean as it comes.** VideoLAN makes it from the ordinary, full (GPL) VLC build for Windows and then deletes a hand-kept list of GPL plug-ins ([their script](https://code.videolan.org/videolan/libvlc-nuget/-/blob/master/package-nuget-win.sh)). Four files that remain say inside that they are GPL:

| File | What it does |
|---|---|
| `codec/libx26410b_plugin.dll` | Makes H.264 video (it holds the x264 library) |
| `lua/liblua_plugin.dll` | Runs VLC's scripts |
| `audio_filter/libdolby_surround_decoder_plugin.dll` | A surround effect |
| `audio_filter/libheadphone_channel_mixer_plugin.dll` | A headphone effect |

A player needs none of them, and each is a separate file. **So we ship a trimmed engine: only the plug-ins on our own list.** A plug-in that VideoLAN adds in a later version is left out until someone checks it and adds it to the list. An automated test fails the build if a file that says GPL is among the shipped ones.

## How it was checked

1. Every VLC plug-in carries its licence as text inside the file. Of 323 files, 318 say LGPL 2.1 or later, 4 say GPL (above) and `libvlc.dll` says nothing.
2. VLC's own build rules (`contrib/src/*/rules.mak` in the 3.0.24 source) show which bundled libraries are GPL. Each of those goes into its own plug-in, and those plug-ins are either already deleted by VideoLAN or left out by us. FFmpeg is not built with its GPL parts.
3. The kept files were searched for traces of the GPL libraries (libdvdcss, libdvdread, liba52, FAAD2, libmad, x264, x265, libmpeg2, libdca, FFTW, libsamplerate, libpostproc). None were found.

**What this does not prove.** The binaries were not rebuilt from source, so what is compiled into each file rests on VideoLAN's published build rules. Legal advice before 1.0 (decision 9) should cover this too.

## What we keep

| Folder | Kept |
|---|---|
| `libvlc.dll`, `libvlccore.dll` | Yes |
| `access` | Reading local files, and web addresses (`libhttp`, `libhttps`, with `misc/libgnutls` for the secure part). Audio CDs (`libcdda`, LGPL, which holds `libcddb`, also LGPL, for a lookup the app never asks for). Other disc, capture and the other network readers are left out until a release needs them |
| `demux`, `codec`, `packetizer` | The readers and decoders. Left out: the x264 maker, other encoders, teletext, MIDI, tracker and game music |
| `audio_filter`, `audio_mixer`, `audio_output` | Yes, without the two GPL effects and the write-to-file output |
| `video_chroma`, `video_filter`, `d3d11`, `d3d9` | Yes |
| `video_output` | Only the one that hands us the picture |
| `text_renderer`, `stream_filter`, `stream_extractor`, `meta_engine`, `logger`, `misc` | Subtitle drawing, archive and tag reading |
| `access_output`, `mux`, `stream_out`, `lua`, `visualization`, `video_splitter`, `services_discovery`, `spu`, `keystore`, `control`, `gui` | No |

The exact list is the build setting in `build/libvlc-windows.props`, added with the first playback code.

## Libraries inside the kept files

The Windows package carries no licence texts, so each licence below was read from the library's source release: the version VLC 3.0.24's build rules name. Where a library offers a choice, the one we take is written first.

| Library | Licence |
|---|---|
| VLC itself (LibVLC and its plug-ins) | LGPL 2.1 or later |
| FFmpeg (decoders and readers) | LGPL 2.1 or later |
| FriBidi, mpg123, libmatroska, libebml, libdvbpsi, soxr, libspatialaudio, libiconv, gettext's `libintl`, libgcrypt, libgpg-error | LGPL 2.1 or later |
| TagLib | LGPL 2.1 or MPL 1.1 |
| FreeType | FreeType Licence (asks for a credit) |
| dav1d, libaom, libvpx, libogg, libvorbis, libtheora, Speex, SpeexDSP, Opus, libkate, FLAC (the library), libmysofa, OpenJPEG, libarchive | BSD |
| HarfBuzz, libxml2 | MIT |
| libass, fontconfig, libgsm | ISC or a similar short permissive licence |
| zlib, libpng | zlib and libpng licences |
| libjpeg | Independent JPEG Group licence (asks for a credit) |
| GnuTLS 3.8.13 (the version it names itself; inside `libgnutls_plugin.dll`, for https) | LGPL 2.1 or later |
| Nettle and GMP (built into the same plug-in, for GnuTLS) | LGPL 3 or later, the choice we take (both also offer the GPL 2, which we do not use). Text in `licenses/LGPL-3.0.txt` |

Two credits are owed in the app's About box or notices: *"Portions of this software are copyright The FreeType Project"* and *"This software is based in part on the work of the Independent JPEG Group."*

## Hardware video decoding is off unless chosen

On a Mac the engine showed the picture but drew no subtitles on ordinary H.264 video: its hardware decoder makes pictures the subtitles can't be drawn on. Windows with a graphics card is likely to do the same, and the test machines have none, so hardware decoding is off on every system unless the person turns it on (`--avcodec-hw=none`, and `--no-videotoolbox` on a Mac). The cost is more processor use, and very large (4K) video may stutter on a slow computer.

**The switch** (Settings, Video; Tools menu; command list) leaves those options out, so the engine uses what the system has and falls back to software for what it can't do. It is read when the engine starts, so it takes effect at once while playing, from the same place. The tests have no graphics card, so they prove the switch does not break playing, not that a card is used. **Before it is on by default**, try it on real hardware: a video with subtitles (do they show?), a large video (is it smoother, is the processor quieter?), on Windows first, then Mac and Linux.

## Discs (for v1.8)

- **DVD menus are not in the licence-safe package.** `libdvdnav` and `libdvdread` are GPL and VideoLAN removes them. Without them the engine can't open a DVD as a disc.
- **DVD video is read by our own code (1.17.0).** `DvdVideo.cs` reads the disc's index (the IFO files, from public descriptions of the format) and hands the engine the title's parts as one stream. Two things the engine gets wrong on such a stream: its clock starts again at every join, so the time comes from its place in the file and the index; and it numbers sound and subtitle tracks in the order it meets them, so the reader notes that order to give each its language. Nothing undoes copy protection: a scrambled or refused sector is "can't play".
- **Blu-ray is in the package** (`access/liblibbluray_plugin.dll`, LGPL). It is left out of the alpha and can be added for v1.8.

## Linux: built from source

Distributions build VLC and FFmpeg with GPL code, so theirs can't be shipped. `scripts/build-engine-linux.sh` builds FFmpeg 4.4.5 without `--enable-gpl` and VLC 3.0.23 without its GPL options, on Ubuntu 22.04 (so it runs on systems from 2022 on). Some of VLC's own plug-ins are GPL; any file that says so is deleted and named in the build's output. The build fails if FFmpeg doesn't say it is LGPL, if anything left says GPL, or if a plug-in a player needs is missing.

The libraries it takes from Ubuntu (for example GnuTLS, FreeType, libass, FFmpeg's dav1d, SpeexDSP) are under LGPL, BSD, MIT, ISC, zlib and similar licences; each one's licence text is copied into `licenses/engine/`.

Sources: [VLC 3.0.23](https://download.videolan.org/pub/videolan/vlc/3.0.23/vlc-3.0.23.tar.xz), [FFmpeg 4.4.5](https://ffmpeg.org/releases/ffmpeg-4.4.5.tar.xz), and Ubuntu's source packages for the rest. The script is the whole recipe.

## Mac: a listed set from VideoLAN's build

`scripts/build-engine-mac.sh` downloads VLC 3.0.24 from VideoLAN (checked against its SHA-256) and takes `libvlc`, `libvlccore` and the plug-ins named in `build/engine-mac-plugins.txt`. VLC's own build recipe never builds FFmpeg with `--enable-gpl`, and each GPL library (libpostproc, x264, x265, liba52, libmad, FAAD2 and the rest) sits in a plug-in of its own that the list doesn't name; plug-ins that say they are GPL are left out. The kept files were searched for traces of the GPL libraries. The one match, `x264 - core` in the decoder plug-in, is FFmpeg's H.264 reader recognising files that x264 made.

**What this does not prove** is the same as for Windows: these binaries were not rebuilt from source. The libraries inside are the ones listed above for Windows, from the same VLC version. Source: [VLC 3.0.24](https://download.videolan.org/pub/videolan/vlc/3.0.24/vlc-3.0.24.tar.xz).

## Replacing the engine

On every system the engine is separate files beside the app (`libvlc` on Windows, `vlc` on Mac and Linux) that can be replaced, as the LGPL asks.
