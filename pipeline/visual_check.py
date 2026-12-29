"""Measured visual check: native rebuild shots versus the YouTube reference, region by region.

Reads a JSON spec (default docs/visual-pairs.json), and for every region prints the mean colour in CIE Lab for
our shot and the reference frame, the CIEDE2000 difference and PASS/FAIL against a tolerance (default 8, settable
per pair or per region; do not go below about 5, the video is compressed and the reference has other content).
Also saves a contact sheet (ours left, reference right, regions drawn green = PASS, red = FAIL).
Deterministic: stdlib + PIL + numpy only (ffmpeg is called only for references given as {"video": t_seconds}).

Spec format (all rectangles are normalised [x0, y0, x1, y1] in 0..1):
{
  "tolerance": 8,
  "ours_root": "work/runs/native/frozen-src/shots",      # relative to the repo root
  "ref_root": "work/reference/yt-GOMf34z4iJo",
  "pairs": [{
      "id": "P01", "screen": "front end",
      "ours": "0003_FrontEnd_timer.png",                  # relative to ours_root (or absolute)
      "ref": "frames/t0003.jpg",                          # relative to ref_root; or {"video": 12.5} for an exact time
      "tol": 8,                                           # optional pair default
      # a region may also set "metric": "grain" (value = ours/ref high-pass luminance std ratio, tol = max ratio, default 1.5)
      "regions": [{"id": "P01a", "name": "door gold", "ours": [..], "ref": [..] (optional, default = ours), "tol": 8}]
  }]
}
CLI: python3 -m pipeline.visual_check [--spec docs/visual-pairs.json] [--sheet PATH] [--json PATH] [--only P01,P02]
Exit code 0 when every region passes, 1 otherwise.
"""
from __future__ import annotations

import argparse
import json
import math
import subprocess
import sys
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_TOL = 8.0
_WHITE = np.array([0.95047, 1.0, 1.08883])


def srgb_to_lab(rgb: np.ndarray) -> np.ndarray:
    """(...,3) uint8/float 0..255 sRGB to CIE Lab (D65)."""
    c = np.asarray(rgb, dtype=np.float64) / 255.0
    lin = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124564, 0.3575761, 0.1804375],
                  [0.2126729, 0.7151522, 0.0721750],
                  [0.0193339, 0.1191920, 0.9503041]])
    xyz = lin @ m.T / _WHITE
    f = np.where(xyz > 216 / 24389, np.cbrt(xyz), (24389 / 27 * xyz + 16) / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], axis=-1)


def delta_e2000(l1, l2) -> float:
    L1, a1, b1 = l1
    L2, a2, b2 = l2
    c1, c2 = math.hypot(a1, b1), math.hypot(a2, b2)
    cm = (c1 + c2) / 2
    g = 0.5 * (1 - math.sqrt(cm ** 7 / (cm ** 7 + 25 ** 7)))
    a1p, a2p = (1 + g) * a1, (1 + g) * a2
    c1p, c2p = math.hypot(a1p, b1), math.hypot(a2p, b2)
    h1p = math.degrees(math.atan2(b1, a1p)) % 360
    h2p = math.degrees(math.atan2(b2, a2p)) % 360
    dl, dc = L2 - L1, c2p - c1p
    if c1p * c2p == 0:
        dh = 0.0
    else:
        d = h2p - h1p
        dh = d - 360 if d > 180 else d + 360 if d < -180 else d
    dH = 2 * math.sqrt(c1p * c2p) * math.sin(math.radians(dh / 2))
    lm, cmp_ = (L1 + L2) / 2, (c1p + c2p) / 2
    if c1p * c2p == 0:
        hm = h1p + h2p
    elif abs(h1p - h2p) <= 180:
        hm = (h1p + h2p) / 2
    else:
        hm = (h1p + h2p + 360) / 2 if h1p + h2p < 360 else (h1p + h2p - 360) / 2
    t = (1 - 0.17 * math.cos(math.radians(hm - 30)) + 0.24 * math.cos(math.radians(2 * hm))
         + 0.32 * math.cos(math.radians(3 * hm + 6)) - 0.20 * math.cos(math.radians(4 * hm - 63)))
    sl = 1 + 0.015 * (lm - 50) ** 2 / math.sqrt(20 + (lm - 50) ** 2)
    sc, sh = 1 + 0.045 * cmp_, 1 + 0.015 * cmp_ * t
    rt = (-2 * math.sqrt(cmp_ ** 7 / (cmp_ ** 7 + 25 ** 7))
          * math.sin(math.radians(60 * math.exp(-(((hm - 275) / 25) ** 2)))))
    return math.sqrt((dl / sl) ** 2 + (dc / sc) ** 2 + (dH / sh) ** 2 + rt * (dc / sc) * (dH / sh))


def region_lab(img: Image.Image, rect) -> np.ndarray:
    w, h = img.size
    x0, y0, x1, y1 = rect
    box = (int(round(x0 * w)), int(round(y0 * h)), max(int(round(x1 * w)), int(round(x0 * w)) + 1),
           max(int(round(y1 * h)), int(round(y0 * h)) + 1))
    arr = np.asarray(img.convert("RGB").crop(box))
    return srgb_to_lab(arr.reshape(-1, 3)).mean(axis=0)


def region_grain(img: Image.Image, rect) -> float:
    """Std of the luminance after a 5x5 box high-pass (film grain / noise level) in the region, 0..255 units."""
    w, h = img.size
    x0, y0, x1, y1 = rect
    a = np.asarray(img.convert("L").crop((int(x0 * w), int(y0 * h), int(x1 * w), int(y1 * h)))).astype(np.float64)
    if a.shape[0] < 6 or a.shape[1] < 6:
        return 0.0
    k = 5
    c = np.cumsum(np.cumsum(np.pad(a, ((1, 0), (1, 0))), axis=0), axis=1)
    mean = (c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]) / (k * k)
    return float((a[2:-2, 2:-2] - mean).std())


def load_ref(spec: dict, pair: dict, tmp: Path) -> Image.Image:
    ref = pair["ref"]
    base = ROOT / spec.get("ref_root", "work/reference/yt-GOMf34z4iJo")
    if isinstance(ref, dict):
        t = float(ref["video"])
        out = tmp / f"{pair['id']}_{t:.2f}.png"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", f"{t:.3f}", "-i", str(base / "video.mp4"),
                        "-frames:v", "1", str(out)], check=True)
        return Image.open(out).convert("RGB")
    p = Path(ref)
    return Image.open(p if p.is_absolute() else base / p).convert("RGB")


def load_ours(spec: dict, pair: dict) -> Image.Image:
    p = Path(pair["ours"])
    return Image.open(p if p.is_absolute() else ROOT / spec["ours_root"] / p).convert("RGB")


def run(spec: dict, only=None):
    results, tiles = [], []
    with tempfile.TemporaryDirectory() as td:
        for pair in spec["pairs"]:
            if only and pair["id"] not in only:
                continue
            ours, ref = load_ours(spec, pair), load_ref(spec, pair, Path(td))
            drawn = []
            for reg in pair["regions"]:
                ro = reg["ours"]
                rr = reg.get("ref", ro)
                lo, lr = region_lab(ours, ro), region_lab(ref, rr)
                if reg.get("metric") == "grain":
                    # ratio of high-pass luminance std (ours / reference); tolerance is the maximum ratio (default 1.5)
                    go, gr = region_grain(ours, ro), region_grain(ref, rr)
                    de = go / max(gr, 0.05)
                    tol = float(reg.get("tol", 1.5))
                else:
                    de = delta_e2000(lo, lr)
                    tol = float(reg.get("tol", pair.get("tol", spec.get("tolerance", DEFAULT_TOL))))
                results.append({"pair": pair["id"], "region": reg["id"], "name": reg.get("name", ""),
                                "screen": pair.get("screen", ""), "ours_lab": [round(float(v), 1) for v in lo],
                                "ref_lab": [round(float(v), 1) for v in lr], "de": round(de, 1), "tol": tol,
                                "metric": reg.get("metric", "color"),
                                "pass": de <= tol,
                                "dLab": [round(float(a - b), 1) for a, b in zip(lo, lr)]})
                drawn.append((reg["id"], ro, rr, de <= tol))
            tiles.append((pair, ours, ref, drawn))
    return results, tiles


def contact_sheet(tiles, path: Path, tw=800, th=450):
    cols = 2
    rows = (len(tiles) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * 2 * tw, rows * (th + 14)), (30, 30, 30))
    for i, (pair, ours, ref, drawn) in enumerate(tiles):
        ox, oy = (i % cols) * 2 * tw, (i // cols) * (th + 14)
        d0 = ImageDraw.Draw(sheet)
        d0.text((ox + 4, oy + 1), f"{pair['id']} {pair.get('screen', '')}  ours | ref {pair['ref'] if not isinstance(pair['ref'], dict) else pair['ref']['video']}", fill=(255, 255, 0))
        for j, (img, idx) in enumerate(((ours, 1), (ref, 2))):
            im = img.resize((tw, th))
            d = ImageDraw.Draw(im)
            for rid, ro, rr, ok in drawn:
                x0, y0, x1, y1 = ro if idx == 1 else rr
                col = (0, 255, 0) if ok else (255, 0, 0)
                d.rectangle([x0 * tw, y0 * th, x1 * tw, y1 * th], outline=col, width=2)
                d.text((x0 * tw + 2, y0 * th + 2), rid, fill=col)
            sheet.paste(im, (ox + j * tw, oy + 14))
    sheet.save(path, quality=88)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--spec", default=str(ROOT / "docs" / "visual-pairs.json"))
    ap.add_argument("--sheet", default=str(ROOT / "work" / "runs" / "native" / "visual-check-sheet.jpg"))
    ap.add_argument("--json", default="")
    ap.add_argument("--only", default="", help="comma separated pair ids")
    a = ap.parse_args(argv)
    spec = json.loads(Path(a.spec).read_text())
    only = set(filter(None, a.only.split(",")))
    results, tiles = run(spec, only or None)
    print(f"{'region':8} {'pair':5} {'name':28} {'ours Lab':20} {'ref Lab':20} {'dE00':>5} {'tol':>4}  result  (ours - ref)")
    for r in results:
        fl = lambda v: "%5.1f %5.1f %5.1f" % tuple(v)
        print(f"{r['region']:8} {r['pair']:5} {(r['name'] + (' [grain x]' if r['metric'] == 'grain' else ''))[:28]:28} {fl(r['ours_lab'])} {fl(r['ref_lab'])} "
              f"{r['de']:5.1f} {r['tol']:4g}  {'PASS' if r['pass'] else 'FAIL'}   dL {r['dLab'][0]:+.1f} da {r['dLab'][1]:+.1f} db {r['dLab'][2]:+.1f}")
    npass = sum(r["pass"] for r in results)
    print(f"{len(tiles)} pairs, {len(results)} regions: {npass} PASS, {len(results) - npass} FAIL")
    if a.sheet:
        Path(a.sheet).parent.mkdir(parents=True, exist_ok=True)
        contact_sheet(tiles, Path(a.sheet))
        print("contact sheet:", a.sheet)
    if a.json:
        Path(a.json).write_text(json.dumps(results, indent=1))
    return 0 if npass == len(results) else 1


if __name__ == "__main__":
    sys.exit(main())
