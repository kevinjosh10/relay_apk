"""Build the lowercase "relay" wordmark as pure vector outlines.

Owner reference (2026-11-28, final): heavy lowercase grotesk, double-storey "a", straight-cut "y".
(Superseded: Lexend 700 from an earlier reference.) Owner-confirmed 2026-11-28 after side-by-side comparison against their final reference:
Albert Sans 800 (double-storey a, straight y). Glyphs are instanced at WEIGHT and converted to paths,
so apps never need the font to show the wordmark.

Input : design/brand/fonts/albert-sans/AlbertSans-Variable.ttf (OFL 1.1)
Output: design/brand/wordmark/relay-wordmark.svg   (fill = currentColor)
        design/brand/wordmark/relay-wordmark.pathdata.txt  (for Android VectorDrawable / XAML Path / SwiftUI Shape)

Run: uv run --no-project python -P scripts/brand/build_wordmark.py
Requires: fonttools
"""
from __future__ import annotations

import pathlib

from fontTools.pens.boundsPen import BoundsPen
from fontTools.pens.svgPathPen import SVGPathPen
from fontTools.pens.transformPen import TransformPen
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = pathlib.Path(__file__).resolve().parents[2]
FONT = ROOT / "design/brand/fonts/albert-sans/AlbertSans-Variable.ttf"
OUT = ROOT / "design/brand/wordmark"
TEXT = "relay"
WEIGHT = 800
TRACKING = 0  # font units added between letters


def main() -> None:
    font = instancer.instantiateVariableFont(TTFont(FONT), {"wght": WEIGHT})
    cmap, glyphs, hmtx = font.getBestCmap(), font.getGlyphSet(), font["hmtx"]
    upm = font["head"].unitsPerEm

    # First pass: horizontal layout and ink bounds.
    x, layout = 0, []
    bounds = BoundsPen(glyphs)
    for ch in TEXT:
        name = cmap[ord(ch)]
        layout.append((name, x))
        glyphs[name].draw(TransformPen(bounds, (1, 0, 0, 1, x, 0)))
        x += hmtx[name][0] + TRACKING
    xmin, ymin, xmax, ymax = bounds.bounds

    # Second pass: emit paths with y flipped (font units are y-up, SVG is y-down), ink-tight.
    svg_pen = SVGPathPen(glyphs, ntos=lambda v: f"{v:.1f}".rstrip("0").rstrip("."))
    for name, gx in layout:
        glyphs[name].draw(TransformPen(svg_pen, (1, 0, 0, -1, gx - xmin, ymax)))
    d = svg_pen.getCommands()
    w, h = round(xmax - xmin), round(ymax - ymin)

    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / "relay-wordmark.pathdata.txt").write_text(d + "\n", encoding="utf-8")
    (OUT / "relay-wordmark.svg").write_text(
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" role="img" aria-label="relay">\n'
        f"  <!-- Albert Sans wght {WEIGHT}, outlined by scripts/brand/build_wordmark.py. Albert Sans: SIL OFL 1.1. -->\n"
        f'  <path fill="currentColor" d="{d}"/>\n</svg>\n',
        encoding="utf-8",
    )
    print(f"wordmark {TEXT!r}: viewBox 0 0 {w} {h} (upm {upm}), path {len(d)} chars")


if __name__ == "__main__":
    main()
