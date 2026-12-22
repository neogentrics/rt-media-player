# Decisions for the owner

The questions the plan needed answered before building starts, each with its choices, in plain words. **The owner answered on 1 December 2026: he accepted the recommended choice (A) on all eleven**, and on question 11 added what his computer can test. The answer is written under each question. The reasons behind the choices are in the [design note](design-note.md). Saying yes to these is not yet a go for building: step zero and the alpha start only when the owner says so.

## 1. What is the app built with?

**Answered 1 December 2026: A.** Keep C# and Avalonia.

- **A. Keep C# and Avalonia, as the empty skeleton already is. (Recommended)** Best for playing video and discs, and it's the language you know. The cost: the suite's shared themes need a small converter, and the app doesn't share JavaScript code with the others.
- **B. Switch to Electron, like the other apps.** Shares everything directly, but can't play DVDs, DTS or old video formats without a native player bolted on, which brings the same work back.
- **C. Something else (Qt, Rust).** A new language for no clear gain.

## 2. Read aloud from the shared code (`recon-core`): does Media Player take it?

**Answered 1 December 2026: A.** Media Player does not take read aloud.

- **A. No. (Recommended)** A player has nothing to read aloud, and it would mean carrying a second programming system inside the app. The "every app works alone, shares what it needs" rule still holds: it doesn't need it.
- **B. Yes, as a feature** (for example reading out track names). Costs a lot for very little.

## 3. Copy-protected discs and commercial DVDs

**Answered 1 December 2026: A.** Copy-protected discs and commercial DVDs are not supported. The Blu-ray drive changes nothing here; see question 11.

Playing a store-bought DVD or Blu-ray means opening its copy protection. The tool for that is GPL, which can't go in a proprietary app, and the law about it differs by country.

- **A. Don't support them. Play and copy only your own discs and unprotected ones. (Recommended)** Safe to ship everywhere. Matches the roadmap.
- **B. Support them later, after legal advice for each country.** Possible, costs a lawyer and a lot of work.
- **C. Support them now.** Not recommended.

Note: step zero also checks whether even *unprotected* DVD menus can ship in the licence-safe player. If not, v1.8 shrinks to playing the main movie, or goes.

**9 December 2026, the owner's decision on GPL:** stay proprietary for as long as possible. Where a GPL tool blocks a feature, the plan is to write our own version, clean-room from public specifications, never from GPL code. Here that means our own DVD menus, our own CD reading (v1.9) and our own `.sid` player (v1.10 and later), all plans only. The x264 encoder stays out (the player only plays; FFmpeg stays an LGPL file for codecs). Opening copy-protected discs stays out, for legal reasons as well as licence ones. GPL only on the owner's say, from that version forward, kept to a separate library or program. Source: rt-markdown-reader `docs/app-suite.md`, "The owner's decision on GPL".

## 4. Can a skin contain code?

**Answered 1 December 2026: A.** Skins are data, not code.

- **A. No. A skin is pictures plus a simple layout list. (Recommended)** A skin downloaded from anywhere can't do harm. It does everything a skin needs to do.
- **B. Yes, full layout language as in the specification.** More power, and a skin from outside could run things on the person's computer.

## 5. Rare formats

**Answered 1 December 2026: A.** Only tried formats are promised, with a published list. Flash `.swf` is dropped.

The specification lists dozens: DivX menus, Bink, RealMedia, Flash, tracker music and more.

- **A. Promise only what we have tried. Keep a published list of "works" and "fails". Add tracker and game music in v1.10. Drop Flash `.swf`. (Recommended)** Honest, and nothing is promised that the player can't do.
- **B. Promise the whole list.** We can't keep it: some formats have no licence-safe player, and some are dead.

## 6. What does the first alpha hold?

**Answered 1 December 2026: A.** The first alpha is a plain player.

- **A. A plain, solid player: play, queue, subtitles, tags, themes, installer. No skins, no library, no discs. (Recommended)** Useful the day it's installed, and quick to test.
- **B. Include skins.** The skins are the whole point of the app's name, but they're the riskiest part, and a late alpha is a worse test.

## 7. Add-ons from outside (visualisers, effects, tag lookups made by other people)

**Answered 1 December 2026: A.** No add-ons from outside for now.

- **A. Not for now. (Recommended)** Add-on code runs inside the app with the same access, so letting strangers write them needs a plan first. The roadmap parks it.
- **B. Yes, from the start.** Faster to a plug-in system, slower to a safe one.

## 8. Which systems does the alpha run on?

**Answered 1 December 2026: A.** Alpha on Windows, tested by the automated tests on all three systems; full support for all three at 1.0.

- **A. Windows only for the alpha, built and tested by the automated tests on all three; Mac and Linux are fully supported from 1.0. (Recommended)** You test on the machine you have; the other two are covered by the tests until 1.0.
- **B. All three from the first alpha.** Matches the suite's promise earlier, and costs a Mac and Linux build to hand around.

## 9. Codec patents

**Answered 1 December 2026: A.** Ship the player's own decoders everywhere and ask for legal advice before 1.0. **22 December 2026:** the owner said he has what is needed on patents, and told the build to go ahead with 1.0.0.

Playing H.264, HEVC, AAC, AC-3 and DTS can carry patent costs that depend on the country and on whether the codec comes with the system. RT Audio Studio chose to leave out the `.m4b` maker on Linux for this reason.

- **A. Ship the player's own decoders everywhere, and ask for legal advice before 1.0. (Recommended)** Same as VLC. The alpha is for you and a friend, so the risk now is small.
- **B. Use each system's own decoders.** Patents are then the system maker's problem, but you lose many formats and write three versions.
- **C. Fewer formats on Linux, like Audio Studio.** A middle road.

## 10. What comes after the alpha?

**Answered 1 December 2026: A.** The roadmap's order stays.

The roadmap order is: v1.0 finished player, library and playlists, audiobooks, Audio CDs, sound, skins, visualisers, suite links, video discs, CD copying, tracker music.

- **A. Keep that order. (Recommended)** Audiobooks come early because RT Audio Studio will be making them and it needs a place to listen. Skins come after the player is solid.
- **B. Skins earlier**, straight after the library, because they're what makes it Recon's. They then ride on a less-tested player.
- **C. Another order you prefer.**

## 11. Can you test discs?

**Answered 1 December 2026: A, yes.** The Windows PC has a drive that reads CD, DVD and Blu-ray, and the owner has discs ready, so disc work (v1.3, v1.8 and v1.9) can be tested for real on Windows, Blu-ray included. Mac and Linux drives are untested, and the notes say so.

**What the Blu-ray drive changes.** A drive that can *read* Blu-ray doesn't by itself make Blu-ray *playback* possible. What each kind of disc needs:

| Disc | What it needs | Fits the licence-safe player? |
|---|---|---|
| A Blu-ray data disc holding ordinary files (an `.mkv`, `.mp4`) | Nothing special: it plays as files from v1.0. | Yes. |
| A home-made or unprotected Blu-ray video disc (a `BDMV` folder, an image, or the disc) | The player's Blu-ray reader (libbluray, LGPL 2.1, as we understand it). It plays the main movie and the chapters. Menus built in Java, which many Blu-rays use, are not played by the common players, and won't be promised. | Probably yes. **Check** in step zero: is the Blu-ray part in the licence-safe build. |
| A shop-bought Blu-ray | The AACS copy-protection keys, and for some discs BD+ as well. The part that opens AACS is separate, and the keys have to come from somewhere. | Not planned (decision 3). |

So the plan for the owner's drive is: the first test is whether the player can open an unprotected Blu-ray that he made himself, and the roadmap adds Blu-ray to v1.8 for exactly that. Shop-bought discs will not play, and the app says why in plain words instead of showing a blank screen. Copying Blu-rays is not planned.

Audio CDs and DVDs need a working drive and a few discs to try, including a scratched one.

- **A. Yes, there's a CD/DVD drive on the Windows PC and a few discs. (Recommended answer if true.)** v1.3 can be tested for real. Mac and Linux need a drive on those machines too, or those parts stay "built but untested" in the notes.
- **B. No drive.** v1.3, v1.8 and v1.9 can't be tested and wait until you have one.

## 12. DVD menus can't ship: what should v1.8 do?

**Answered 7 December 2026: A.** Keep Blu-ray, and try playing an unprotected DVD's video files. No menus.

Step zero found that the part of the player that opens a DVD as a disc is GPL. Blu-ray reading is not.

- **A. Keep Blu-ray, and play an unprotected DVD's video files one by one if a test shows it works. (Recommended)** No DVD menus.
- **B. Blu-ray only.** No DVD playing in this release.
- **C. Drop v1.8.**

## 13. Does the alpha update itself?

**Answered 7 December 2026: yes.** The first alpha includes the update system, so moving from the alpha to 1.0 needs no reinstall.

## 14. A playlist points at files on another computer: what happens?

**Answered 7 December 2026: ask once before opening them.** For example: "This playlist uses files on SERVER. Open them?" Looking at a network path makes Windows sign in to that computer, so nothing is touched before the person says yes.

## 15. What should the player look like?

**Answered 7 December 2026, after trying the first alpha: three layouts the person can switch between.** The alpha played and kept its place, but looked like a box that plays music: things not lined up, odd shapes, buttons in odd places, no menu bar. From mock-ups the owner chose:

- **Three layouts, chosen in a Settings window and in the View menu:** Library (the usual one), Classic and Compact. They may become skins in 1.5.
- **A real menu bar** in all three: File, Play, View, Tools, Help.
- **Familiar to someone who used Windows Media Player, without copying it.**
- **Not flat:** depth, raised round buttons, a glossy round play button and shaded bars, in every theme.
- **No dead controls.** The library sections wait for 1.1 and the sound bars for 1.6.

This is the work of `0.1.0-alpha.2`.
