#!/usr/bin/env python3
"""Writes the skins that come with the player into src/ReconMediaPlayer.App/Skins/.

All artwork is drawn here; nothing is copied from another player. Needs Pillow.
"""
import io
import json
import zipfile
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

OUT = Path(__file__).resolve().parent.parent / "src" / "ReconMediaPlayer.App" / "Skins"


def part(kind, x, y, w, h, does="", **more):
    return {"kind": kind, "does": does, "x": x, "y": y, "width": w, "height": h, **more}


def write(file, manifest, parts, pictures=()):
    OUT.mkdir(parents=True, exist_ok=True)
    entries = [("manifest.json", json.dumps({"reconskin": 1, "author": "Recon Towers", **manifest}, indent=1).encode()),
               ("layout.json", json.dumps({"parts": parts}, indent=1).encode()), *pictures]
    with zipfile.ZipFile(OUT / file, "w", zipfile.ZIP_DEFLATED) as z:
        for name, data in entries:
            # A fixed date, so the same drawing gives the same file.
            z.writestr(zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0)), data, zipfile.ZIP_DEFLATED)


def button(does, x, y, size, color="@text", **more):
    return part("button", x, y, size, size, does, color=color, radius=size / 2, **more)


def mini():
    parts = [part("panel", 0, 0, 440, 68, fill="@surface", radius=14, color="@accent"),
             part("cover", 10, 10, 48, 48, radius=8),
             part("text", 68, 10, 180, 22, "ticker", color="@text", size=14),
             part("slider", 68, 34, 180, 24, "position", color="@accent"),
             button("previous", 256, 18, 32),
             button("play", 292, 14, 40, "@onaccent", fill="@accent"),
             button("next", 336, 18, 32),
             button("plain", 378, 20, 28, "@soft"),
             button("close", 408, 20, 28, "@soft")]
    write("mini.reconskin", {"name": "Mini-player", "width": 440, "height": 68, "onTop": True}, parts)


def modern():
    parts = [part("panel", 0, 0, 360, 440, fill="@surface", radius=28, color="@accent"),
             button("plain", 276, 12, 28, "@soft"), button("minimize", 304, 12, 28, "@soft"), button("close", 320 + 12, 12, 28, "@soft"),
             part("panel", 24, 48, 312, 196, fill="#FF000000", radius=12),
             part("screen", 28, 52, 304, 188),
             part("text", 24, 254, 312, 26, "ticker", color="@text", size=17, align="center"),
             part("text", 24, 280, 312, 20, "details", color="@soft", size=12, align="center"),
             part("slider", 24, 302, 312, 28, "position", color="@accent"),
             part("text", 24, 330, 80, 18, "position", color="@soft", size=12),
             part("text", 256, 330, 80, 18, "duration", color="@soft", size=12, align="right"),
             button("shuffle", 40, 360, 32), button("previous", 96, 356, 40),
             button("play", 152, 348, 56, "@onaccent", fill="@accent"),
             button("next", 224, 356, 40), button("repeat", 288, 360, 32),
             button("mute", 62, 408, 24), part("slider", 92, 406, 176, 28, "volume", color="@accent"),
             button("equaliser", 276, 408, 24)]
    write("modern.reconskin", {"name": "Modern", "width": 360, "height": 440}, parts)


def classic():
    """A brushed-metal deck with a round speaker pod standing up on the right: not a rectangle."""
    s = 4  # drawn large and scaled down, for smooth edges
    w, h = 520, 270
    shape = Image.new("L", (w * s, h * s), 0)
    d = ImageDraw.Draw(shape)
    d.rounded_rectangle([0, 46 * s, w * s - 1, h * s - 1], radius=44 * s, fill=255)
    d.ellipse([356 * s, 0, 508 * s, 152 * s], fill=255)

    metal = Image.new("RGB", (w * s, h * s))
    m = ImageDraw.Draw(metal)
    for y in range(h * s):
        t = y / (h * s)
        band = 1 if (y // s) % 3 == 0 else 0
        v = int(208 - 96 * t + 40 * max(0, 1 - abs(t - 0.22) * 5) - 7 * band)
        m.line([(0, y), (w * s, y)], fill=(v - 8, v, v + 14))
    # One line round the whole outline: the two shapes drawn inset, one inside the other.
    def inset(by):
        mask = Image.new("L", shape.size, 0)
        i = ImageDraw.Draw(mask)
        i.rounded_rectangle([by * s, (46 + by) * s, (w - by) * s, (h - by) * s], radius=(44 - by) * s, fill=255)
        i.ellipse([(356 + by) * s, by * s, (508 - by) * s, (152 - by) * s], fill=255)
        return mask

    metal.paste((70, 82, 104), (0, 0), ImageChops.subtract(inset(3), inset(5)))
    edge = ImageDraw.Draw(metal)
    # The display, and the pod's speaker rings.
    edge.rounded_rectangle([22 * s, 66 * s, 338 * s, 156 * s], radius=10 * s, fill=(10, 24, 18), outline=(52, 62, 80), width=3 * s)
    for r in range(62, 8, -7):
        edge.ellipse([(432 - r) * s, (76 - r) * s, (432 + r) * s, (76 + r) * s], outline=(60, 72, 96), width=2 * s)
    edge.ellipse([420 * s, 64 * s, 444 * s, 88 * s], fill=(40, 50, 70))

    picture = metal.convert("RGBA")
    picture.putalpha(shape)
    picture = picture.resize((w, h), Image.LANCZOS)
    png = io.BytesIO()
    picture.save(png, "PNG", optimize=True)

    ink, lit, key = "#FF15202F", "#FF7DFFB2", "#FFDDE4F0"
    parts = [part("text", 36, 74, 288, 26, "ticker", color=lit, size=17),
             part("text", 36, 102, 288, 20, "details", color="#FF4FBF86", size=12),
             part("text", 36, 126, 160, 22, "time", color=lit, size=14),
             part("visualiser", 204, 124, 122, 26, "bars", color=lit),
             part("slider", 22, 164, 316, 28, "position", color="#FF1F6F4A"),
             button("previous", 24, 204, 38, ink, fill=key), button("play", 70, 198, 50, ink, fill=key),
             button("stop", 128, 204, 38, ink, fill=key), button("next", 174, 204, 38, ink, fill=key),
             button("open", 228, 208, 30, ink, fill=key), button("shuffle", 262, 208, 30, ink, fill=key),
             button("repeat", 296, 208, 30, ink, fill=key),
             button("mute", 340, 208, 30, ink), part("slider", 374, 208, 120, 30, "volume", color="#FF2E4470"),
             button("equaliser", 352, 170, 26, ink),
             button("plain", 396, 170, 26, ink), button("minimize", 428, 170, 26, ink), button("close", 460, 170, 26, ink)]
    write("classic.reconskin", {"name": "Classic", "width": w, "height": h, "background": "background.png"},
          parts, [("background.png", png.getvalue())])


if __name__ == "__main__":
    mini()
    modern()
    classic()
    for f in sorted(OUT.glob("*.reconskin")):
        print(f.name, f.stat().st_size)
