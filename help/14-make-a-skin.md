# Make your own skin

A skin is a zip file with the name ending `.reconskin`. It holds `manifest.json`, `layout.json` and any PNG pictures.

## A tiny one

`manifest.json`:

```
{ "reconskin": 1, "name": "Pebble", "author": "You",
  "width": 260, "height": 80 }
```

`layout.json`:

```
{ "parts": [
  { "kind": "panel", "x": 0, "y": 0, "width": 260, "height": 80,
    "fill": "@surface", "color": "@accent", "radius": 40 },
  { "kind": "text", "does": "ticker", "x": 30, "y": 8,
    "width": 200, "height": 22 },
  { "kind": "button", "does": "play", "x": 100, "y": 34,
    "width": 40, "height": 40 },
  { "kind": "button", "does": "plain", "x": 160, "y": 40,
    "width": 28, "height": 28 }
] }
```

Zip the two files (not the folder around them), change `.zip` to `.reconskin`, and add it in **Preferences**.

## The manifest

- `width` and `height`: the window, 120 to 1600 by 40 to 1200.
- `background`: a PNG drawn behind everything. Where it is see-through, so is the window.
- `onTop`: `true` to stay above other windows.

## The parts

Every part has `x`, `y`, `width` and `height`, inside the window. Later parts are drawn over earlier ones.

- `panel`: a box. `fill`, `color` (its edge), `radius`.
- `picture`: a PNG, named by `image`.
- `cover`: the cover of what is playing.
- `screen`: video, or the cover for a song.
- `visualiser`: the sound, drawn. `does` can be `bars`, `scope` or `flow`, or be left out for the style chosen in the player. `color` for its lines.
- `button`: `does` is `play`, `stop`, `previous`, `next`, `mute`, `shuffle`, `repeat`, `open`, `equaliser`, `plain`, `minimize` or `close`. Give it `image`, `over` and `down` pictures, or leave them out for the player's own mark in `color` on `fill`.
- `slider`: `does` is `position` or `volume`. `color` for the filled part and the knob.
- `text`: `does` is `title`, `details`, `time`, `position`, `duration` or `ticker` (moves when it doesn't fit). `size`, `color`, `align`.

A colour is `#RRGGBB`, `#AARRGGBB`, or one of the theme's: `@accent`, `@onaccent`, `@surface`, `@text`, `@soft`.

Give every skin a `plain` button, so there is an obvious way back.

## Limits

The file up to 20 MB, 64 MB unpacked, 100 files, 100 parts, and pictures up to 4096 pixels a side.
