"""Derive technical logo formats from the supplied master, reproducibly.

Input : design/brand/logo/relay-mark-original.png  (white mark on black, as supplied)
Output: design/brand/logo/derived/
  relay-mark-white.png      white mark, transparent background, tight crop + padding (1024 px)
  relay-mark-black.png      black mark, transparent background (1024 px)
  relay-app-icon-1024.png   white mark centred on a black square (app-icon master)
  relay-mark.svg            vector trace (currentColor), PENDING OWNER REVIEW
  relay-mark.pathdata.txt   SVG/VectorDrawable path data in a 1024 x 1024 viewport
  trace-report.json         fidelity of the trace vs the master (IoU)

The master is never modified. The trace is a reproduction for scalable formats,
not a redesign; it stays labelled "pending owner review" until approved.

Run: python -P scripts/brand/build_logo_assets.py
Requires: numpy, opencv-python, pillow
"""
from __future__ import annotations

import hashlib
import json
import pathlib

import cv2
import numpy as np
from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parents[2]
MASTER = ROOT / "design/brand/logo/relay-mark-original.png"
OUT = ROOT / "design/brand/logo/derived"
MASTER_SHA256 = "e70822bd3ac51d5a5f4b586e6e9988534f3e8d3941ebd577206a476a14760e51"

CANVAS = 1024          # output square size
MARK_FRACTION = 0.80   # mark's longest side as a fraction of the canvas (transparent marks)
ICON_FRACTION = 0.62   # mark size inside the app icon square
UPSCALE = 4            # supersampling before contour tracing
SMOOTH_STEP = 64       # keep every Nth contour point (upscaled px) before curve fitting.
                       # Tuned 2026-11-28: 64 -> IoU 0.994 / 9 KB path; 16 -> 0.997 / 36 KB; 128 fails MIN_IOU.
MIN_IOU = 0.985        # trace must match the master at least this well


def load_alpha() -> np.ndarray:
    data = MASTER.read_bytes()
    digest = hashlib.sha256(data).hexdigest()
    if digest != MASTER_SHA256:
        raise SystemExit(f"master logo changed (sha256 {digest}); update MASTER_SHA256 deliberately")
    gray = np.asarray(Image.open(MASTER).convert("L"), dtype=np.float32) / 255.0
    return gray  # white mark => luminance is coverage (anti-aliasing preserved)


def crop_to_mark(alpha: np.ndarray) -> np.ndarray:
    ys, xs = np.nonzero(alpha > 0.02)
    return alpha[ys.min(): ys.max() + 1, xs.min(): xs.max() + 1]


def place(alpha: np.ndarray, fraction: float) -> np.ndarray:
    h, w = alpha.shape
    scale = (CANVAS * fraction) / max(h, w)
    nh, nw = round(h * scale), round(w * scale)
    resized = cv2.resize(alpha, (nw, nh), interpolation=cv2.INTER_CUBIC if scale > 1 else cv2.INTER_AREA)
    canvas = np.zeros((CANVAS, CANVAS), dtype=np.float32)
    y0, x0 = (CANVAS - nh) // 2, (CANVAS - nw) // 2
    canvas[y0: y0 + nh, x0: x0 + nw] = np.clip(resized, 0, 1)
    return canvas


def rgba(alpha: np.ndarray, value: int) -> Image.Image:
    a = (alpha * 255).round().astype(np.uint8)
    rgb = np.full(a.shape + (3,), value, dtype=np.uint8)
    return Image.fromarray(np.dstack([rgb, a]), "RGBA")


def catmull_rom_path(points: np.ndarray) -> str:
    """Closed Catmull-Rom spline through points, emitted as cubic Bezier segments."""
    n = len(points)
    parts = [f"M{points[0][0]:.1f} {points[0][1]:.1f}"]
    for i in range(n):
        p0, p1, p2, p3 = points[i - 1], points[i], points[(i + 1) % n], points[(i + 2) % n]
        c1 = p1 + (p2 - p0) / 6.0
        c2 = p2 - (p3 - p1) / 6.0
        parts.append(f"C{c1[0]:.1f} {c1[1]:.1f} {c2[0]:.1f} {c2[1]:.1f} {p2[0]:.1f} {p2[1]:.1f}")
    parts.append("Z")
    return "".join(parts)


def flatten(points: np.ndarray, steps: int = 8) -> np.ndarray:
    """Sample the same Catmull-Rom spline densely, for rasterizing the trace back."""
    n = len(points)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = points[i - 1], points[i], points[(i + 1) % n], points[(i + 2) % n]
        c1 = p1 + (p2 - p0) / 6.0
        c2 = p2 - (p3 - p1) / 6.0
        for t in np.linspace(0, 1, steps, endpoint=False):
            u = 1 - t
            out.append(u**3 * p1 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t**3 * p2)
    return np.array(out)


def trace(alpha_canvas: np.ndarray) -> tuple[str, float, int]:
    big = cv2.resize(alpha_canvas, None, fx=UPSCALE, fy=UPSCALE, interpolation=cv2.INTER_CUBIC)
    mask = (big >= 0.5).astype(np.uint8)
    contours, hierarchy = cv2.findContours(mask, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE)
    paths, polys = [], []
    for c in contours:
        if cv2.contourArea(c) < 64 * UPSCALE * UPSCALE:
            continue  # speckle
        pts = c[:, 0, :].astype(np.float64)[::SMOOTH_STEP] / UPSCALE
        paths.append(catmull_rom_path(pts))
        polys.append(flatten(pts))
    # Fidelity check: rasterize the trace (even-odd, like the SVG) and compare to the master mask.
    raster = np.zeros((CANVAS * UPSCALE, CANVAS * UPSCALE), dtype=np.uint8)
    for poly in polys:
        layer = np.zeros_like(raster)
        cv2.fillPoly(layer, [np.round(poly * UPSCALE).astype(np.int32)], 1)
        raster ^= layer
    inter = np.logical_and(raster, mask).sum()
    union = np.logical_or(raster, mask).sum()
    return "".join(paths), float(inter / union), len(paths)


def main() -> None:
    OUT.mkdir(parents=True, exist_ok=True)
    alpha = crop_to_mark(load_alpha())

    mark = place(alpha, MARK_FRACTION)
    rgba(mark, 255).save(OUT / "relay-mark-white.png", optimize=True)
    rgba(mark, 0).save(OUT / "relay-mark-black.png", optimize=True)

    icon_alpha = place(alpha, ICON_FRACTION)
    icon = np.dstack([np.repeat((icon_alpha * 255).round().astype(np.uint8)[..., None], 3, axis=2),
                      np.full(icon_alpha.shape, 255, dtype=np.uint8)])
    Image.fromarray(icon, "RGBA").convert("RGB").save(OUT / "relay-app-icon-1024.png", optimize=True)

    path_data, iou, subpaths = trace(mark)
    (OUT / "relay-mark.pathdata.txt").write_text(path_data + "\n", encoding="utf-8")
    svg = (
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {CANVAS} {CANVAS}" role="img" aria-label="Relay">\n'
        f"  <!-- Auto-traced from relay-mark-original.png by scripts/brand/build_logo_assets.py. "
        f"PENDING OWNER REVIEW. IoU vs master = {iou:.4f} -->\n"
        f'  <path fill="currentColor" fill-rule="evenodd" d="{path_data}"/>\n</svg>\n'
    )
    (OUT / "relay-mark.svg").write_text(svg, encoding="utf-8")

    report = {"master_sha256": MASTER_SHA256, "iou": round(iou, 5), "min_iou": MIN_IOU,
              "subpaths": subpaths, "viewport": CANVAS, "status": "pending owner review"}
    (OUT / "trace-report.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report))
    if iou < MIN_IOU:
        raise SystemExit(f"trace fidelity {iou:.4f} below {MIN_IOU}")


if __name__ == "__main__":
    main()
