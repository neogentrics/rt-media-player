# Design note: how RT Media Player is built

Written 1 December 2026 by the Dev Department, with the roadmap. For each main choice: the options, what each costs, and the pick with its reason. The owner accepted all the picks on 1 December 2026 ([decisions](decisions.md)); building starts only when he says so. Facts about licences came from the projects' own pages and are marked **check** where step zero or the first `THIRD_PARTY_NOTICES.md` must confirm them from the real package. This is not legal advice.

## The one thing that is different from the other apps

Every other Recon Towers app is a web-style app (Electron). The shared themes (`recon-theme`) are CSS, and the shared code (`recon-core`) is JavaScript. RT Media Player's skeleton is C# with Avalonia. That is a good fit for a media player, but it means the two shared repos can't be dropped in as they are. Both ways of dealing with that are below.

## 1. What the app is written in

| Option | For | Against |
|---|---|---|
| **C# on .NET 10 with Avalonia** (pick) | The skeleton already is this. The owner knows C#. Fast, native, free-shaped windows, one code base for Windows, Mac and Linux. Avalonia is MIT. | Shared CSS and JavaScript need a small bridge (sections 6 and 7). Fewer people know it than know web code. |
| Electron, like the other apps | Shares themes and `recon-core` directly. Same tools as the rest of the suite. | The built-in video player can't play DVDs, AC-3/DTS sound, WMV, DivX, RealMedia or most legacy video, so a native engine would be needed *anyway*, and putting a native video into an Electron window is fragile on Mac and Linux. |
| Qt (C++) | The best-known toolkit for media players, with video built in. | A new language, a licence to manage (LGPL, with rules about how it's linked), and none of the owner's C# knowledge helps. |
| Tauri or Rust | Small and fast. | The web view's video has the same limits as Electron's, plus a new language. |

**.NET version:** .NET 8 and 9 stopped getting security fixes on 10 November 2026. .NET 10 is long-term supported to November 2028, so the project moves to it in step zero. A media player opens files from strangers, so fixes matter ([Microsoft's support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)).

## 2. What plays the sound and video

| Option | Licence | For | Against |
|---|---|---|---|
| **LibVLC through LibVLCSharp** (pick) | Engine: LGPL 2 or later. Wrapper: LGPL 2.1. | Plays almost everything, including discs, streams and subtitles; hardware decoding; a .NET wrapper that is kept up to date. Already the choice in the specification. | LGPL means: ship it as separate files the person could replace, say so in the notices, and don't mix in the engine's GPL-only parts. **Check:** the exact package we ship (VideoLAN publishes a separate GPL build, so there are two). |
| libmpv | GPL by default; LGPL if built with the GPL parts off | Excellent picture quality and scripting. | We'd have to build it ourselves in LGPL mode with an LGPL-only FFmpeg on three systems, the .NET wrapper is small and less kept up, and its DVD menus are weaker. |
| FFmpeg directly | LGPL if built without GPL parts | Full control. | We would write timing, sync, subtitles, hardware decoding and device handling ourselves. Months of work that LibVLC already does. |
| Each system's own player (Media Foundation, AVFoundation, GStreamer) | The system's | The system vendor has already paid for the codecs' patent licences. | Three different code paths, and fewer formats on each. |

**Pick: LibVLC.** VideoLAN says plainly that non-GPL applications can be built on libVLC if the LGPL's terms are followed, and recommends keeping the app clearly apart from the library ([VideoLAN on LGPL libVLC](https://videolan.org/press/lgpl-libvlc.html), [the wiki](https://wiki.videolan.org/LibVLC)). The wrapper also has an optional paid commercial licence from Videolabs (about $800 a year) for people who don't want to follow the LGPL; we don't need it ([Videolabs](https://videolabs.io/products/libvlcsharp-commercial-license/)).

**Settled in step zero:** the parts and licences are listed in [the player engine](player-engine.md). The package VideoLAN labels LGPL still holds four GPL files, so we ship a trimmed set. DVD menus are not licence-safe; Blu-ray reading is.

**What step zero had to settle about LibVLC:**
- Whether any part in the package we ship is GPL. As we understand it, the DVD-menu libraries (`libdvdread`, `libdvdnav`) are GPL, and `libdvdcss`, which opens copy-protected discs, is GPL too. If the licence-safe build leaves out DVD menus, v1.8 shrinks or is dropped. **Check.**
- Codec patents: playing H.264, HEVC, AAC, AC-3 and DTS may carry patent duties that differ by country and system. RT Audio Studio chose not to ship an AAC *encoder* on Linux for this reason (its decision 7). A *player* has the same question, so the owner decides who carries it (decision 9).

**Video inside a skinned window.** In LibVLCSharp's Avalonia support the video is drawn in a native child window, which sits above any button drawn on top of it. That breaks "buttons over the picture" and the see-through skin shapes. The alternative is to take each frame and draw it ourselves, which is slower for big pictures but removes the problem. Step zero tries both on all three systems.

**Result of step zero (7 December 2026): take each frame and draw it ourselves.** Tried side by side on Linux (a virtual screen, no graphics card): a button placed over the engine's own video window was completely hidden by the picture, and the same button over frames we draw was fully visible. Drawing frames is also what skins need, since the picture is then an ordinary part of the window. The cost, decoding H.264 and copying every frame on that machine: about half of one processor core at 1080p 30 with no frames lost, and about one and a half cores at 4K 30 with one frame lost in eight seconds. The cost of putting the frames on screen comes on top and was not measured. **Not yet tried:** Windows and Mac, hardware decoding, and see-through window corners.

## 3. Sound processing: equaliser and visualiser

The specification names NAudio. NAudio's speaker output is Windows-only, so it can't be the cross-platform base. Options:

| Option | Licence | Verdict |
|---|---|---|
| **LibVLC's own 10-band equaliser** (pick for the equaliser) | with LibVLC | Free, works on all three systems, no extra code. |
| **Tap the sound as numbers** from LibVLC, run our own spectrum maths, and output through a small cross-platform audio library | the output library must be MIT or similar | Needed for the visualiser. This takes over the output device, so step zero checks that picture and sound stay in step. |
| NAudio only for the maths | MIT | Possible, but the maths is a short function we can write ourselves. |

Pick: LibVLC's equaliser for v1.4; for v1.6, whichever of the tap methods step zero shows keeps sync.

**Result of step zero (7 December 2026): the tap works and can keep sync.** With both sound and pictures handed to the program, the engine delivered the sound about 1.1 seconds before it was due (at the very start, 90 milliseconds), each block stamped with the exact time it should be heard, with no jumps between blocks. The pictures changed within 11 milliseconds of that clock over six seconds. So our own output has time to play each block on time, provided the audio library reports its own delay. The last 25 milliseconds of the test file's sound never arrived, so the end of a track needs care (it matters for gapless playback). **Not yet tried:** a real output library and real speakers, which is where drift would show; Windows and Mac. The alpha doesn't tap the sound: it lets the engine play it.

## 4. Skins

The specification has skins as ZIP files with a `layout.xaml`. **The risk:** loading XAML from a stranger's file lets the file create program objects and bind them to commands. A skin shared on the internet could do more than draw buttons.

| Option | Verdict |
|---|---|
| **Skins are data** (pick): a manifest, pictures, and a small layout file in JSON listing only known parts (button, slider, display, visualiser) with positions and pictures. No code. Sizes and paths are checked. | Safe to download. Less than WMP's skin language, but enough for everything a skin does. |
| Skins hold full XAML | Powerful, and can run things. A skin from outside would be as risky as an add-on. |
| Skins are code plug-ins | The same, worse. |

A bad skin must never stop the app opening: it falls back to the plain window. Archives are checked for paths that try to leave their folder, for size, and for the number of files.

**Window shape.** Avalonia supports see-through windows. Clicking through the see-through parts is native on Windows and Mac, and needs extra work on Linux. Step zero tests it.

## 5. Library, tags and the rest of the parts

| Job | Pick | Licence | Note |
|---|---|---|---|
| Window kit | Avalonia 11 | MIT | Take the newest 11.x when building. |
| Code structure | CommunityToolkit.Mvvm | MIT | Already in the skeleton. |
| Library database | Microsoft.Data.Sqlite | MIT (SQLite is public domain) | One local file. |
| Reading and writing tags | TagLibSharp | LGPL 2.1 | ATL .NET is MIT, but it depends on a text-detector package that does not include its licence, so it was not taken. |
| Playlist formats | our own small readers | ours | M3U, PLS, XSPF, WPL, CUE are simple text or XML. |
| Online names for CDs, covers | our own small client for MusicBrainz and Cover Art Archive | their data is open | Opt-in only, sends the disc number and nothing else, with a polite identifying header. |
| Tracker music | libopenmpt | BSD | v1.10. |
| Game music | Game_Music_Emu | LGPL 2.1 | v1.10, dynamic. |
| MIDI | FluidSynth | LGPL 2.1 | v1.10, dynamic. |
| Blu-ray (unprotected) | libbluray, inside the player | LGPL 2.1, **check** it is in the licence-safe build | v1.8. Java menus (BD-J) aren't played. Shop-bought discs need AACS keys and aren't planned. |
| C64 SID | none yet | the common player (libsidplayfp) is GPL | Blocked; see Later. |
| Raw CD reading for copying | our own per system | ours | The usual free libraries (cdparanoia, libcdio) are GPL. |
| Updates and installers | Velopack | MIT, **check** | Installer and self-update for .NET apps on Windows, Mac and Linux. The other apps use Electron's updater, which doesn't apply here. |
| Tests | xUnit, Avalonia's headless test mode | MIT / Apache | Plus CI on Windows, Mac and Linux. |

Rule from `CONTRIBUTING.md` stays: every library's licence is read from the package itself when it's added, written in the pull request, and added to `THIRD_PARTY_NOTICES.md`. LGPL parts are shipped as separate replaceable files, never merged into our program.

## 6. Shared themes (`recon-theme`)

Its themes are CSS files: tokens like `--text`, `--accent`, `--chrome`, the ten themes, and the Solid, Metallic and Glass looks. A .NET app can't read CSS, so:

| Option | Verdict |
|---|---|
| **A small script copies the theme files at a pinned tag, with a lock file and a drift test, and the app reads the CSS tokens itself** (pick, as built) | Same pattern as `theme-sync.mjs` in the other apps: pin a tag, copy, test fails if edited by hand. The copy is in `src/ReconMediaPlayer.Core/Theming/recon` and the script is `scripts/theme-sync.mjs`. Nothing generated can fall out of step. The contrast tests run on the colours the app really uses. |
| Ask `recon-theme` to publish `tokens.json` beside the CSS | A small ask of the theme session that makes the script trivial and removes any guessing at CSS. Recommended as part of the same work. |
| Copy the colours by hand | Drifts the first time a theme is fixed. No. |

**Themes and skins are two layers.** Themes colour the app's normal windows: library, settings, dialogs, and the plain player. A skin replaces the player window only, and a stock skin follows the theme. **Looks:** Solid is easy. Metallic is gradients. Glass wants a blurred background, which Avalonia can do on Windows and Mac but not on every Linux desktop, so Glass falls back to a calm solid look there, the way the shared looks already step aside for High Contrast.

## 7. Shared code (`recon-core`)

Today it holds one thing: read aloud with natural voices, in JavaScript with a speech model. **Media Player has no job for it.** A player reads nothing aloud, and screen readers already announce what's on screen. Taking it in would also mean bundling Node.js into a C# app. Pick: don't take it. The rule "an app takes in what it needs" still holds, because it doesn't need it. If a future piece of `recon-core` is useful here (for instance anything not tied to JavaScript), it comes in by the same pinned-copy method.

## 8. Fit with the other apps

| Neighbour | What it owns | What Media Player does about it |
|---|---|---|
| RT Audio Studio | Recording, editing, cleaning, making `.m4b` and podcast files | Never edits or records. It *plays* the results: chapters, remembers the place, speed. |
| Recon Browser | Its own Audio Grabber, and its "send grabbed audio to Audio Studio" is on hold | Can be offered as a place to play a saved file. Nothing built until that is decided. |
| RT Markdown Reader | Natural voices, audiobook export | No overlap. Media Player plays the export. |
| Any app | Hand-off by App Link | Same rules, written in C#. The protocol doesn't depend on the language. It is off until the person turns it on. |

**App Link and media.** `open_document` is for text. Handing over a sound or video file needs either the no-link road (the system's *Open With*, which already exists) or a new request. Pick: use *Open With* first and propose a new request only if the hub wants it.

## 9. Safety of files, discs and skins

A player opens untrusted files all day. Rules:

- Updates of LibVLC are shipped promptly: a broken decoder is the main risk and the fix comes from upstream.
- A file that crashes playback must not crash the app (v1.0): it is skipped with a message.
- Skins and any future add-on are data, or code that is contained (section 4, Later).
- Nothing is fetched unless the person asked: a web address, a CD name lookup and an update check are the only network uses, each visible and each switchable.
- Disc copying and copy-protected discs have legal limits that vary by country: unprotected discs only, and the roadmap holds legal checks in front of v1.3, v1.8 and v1.9.

## 10. The skeleton that exists now

The repository holds a first app shell, plugin interfaces, a stub equaliser, a stub disc manager and ripper, a playlist manager and a skin loader: about 540 lines, none of it playing anything, and the app doesn't yet reference LibVLC. It had compile errors until pull request 12, which made the minimum fixes so CI on `main` builds again. Step zero keeps the app shell and the skin manifest idea, and removes the plug-in interfaces and stubs that nothing uses, so the code starts honest.

## Sources

- [VideoLAN: LGPL libVLC](https://videolan.org/press/lgpl-libvlc.html) and the [LibVLC wiki](https://wiki.videolan.org/LibVLC)
- [Videolabs: LibVLCSharp commercial licence](https://videolabs.io/products/libvlcsharp-commercial-license/)
- [Microsoft: .NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core) and [the 8 and 9 end-of-support notice](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/)
- [mpv's copyright file](https://raw.githubusercontent.com/mpv-player/mpv/master/Copyright) (GPL by default, LGPL mode available)
- From the suite: `docs/app-suite.md`, `docs/app-features.md`, `docs/app-link.md` and `docs/app-theming.md` in RT Markdown Reader; `neogentrics/recon-core` and `neogentrics/recon-theme`; RT Audio Studio's `ROADMAP.md` and `docs/decisions.md`
