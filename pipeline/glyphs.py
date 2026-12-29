"""Replace the game's PS4 button prompts with keyboard keys.

The prompt textures are uncompressed RGBA32 in the game's .resS files. This
step copies each affected .resS into the shadPS4 mods overlay folder
(<game>-mods, which wins over the base game and the patch) and overwrites the
texture bytes in place with a keycap of the same size. Every texture is
checked by its sha256 first, so another game version stops the step instead
of corrupting data.

Usage: python3 -m pipeline.glyphs <base folder> <patch folder> <mods folder> <font.ttf>
"""
from __future__ import annotations

import hashlib
import json
import shutil
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

TABLE = Path(__file__).with_name("glyphs.json")


class GlyphError(Exception):
    pass


def keycap(label: str, width: int, height: int, font_path: str) -> Image.Image:
    """White rounded key with the label cut out, like the original glyphs
    (white shape, transparent symbol)."""
    scale = 4
    w, h = width * scale, height * scale
    shape = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(shape)
    pad = int(w * 0.03)
    d.rounded_rectangle((pad, pad, w - pad, h - pad), radius=int(w * 0.2), fill=255)
    size = int(h * (0.52 if len(label) == 1 else 0.36 if len(label) <= 3 else 0.29))
    font = ImageFont.truetype(font_path, size)
    box = d.textbbox((0, 0), label, font=font)
    tx = (w - (box[2] - box[0])) / 2 - box[0]
    ty = (h - (box[3] - box[1])) / 2 - box[1]
    d.text((tx, ty), label, font=font, fill=0)
    alpha = shape.resize((width, height), Image.LANCZOS)
    img = Image.new("RGBA", (width, height), (255, 255, 255, 0))
    img.putalpha(alpha)
    return img


def apply(base: Path, patch: Path, mods: Path, font_path: str) -> list[str]:
    table = json.loads(TABLE.read_text())
    roots = {"base": Path(base), "patch": Path(patch)}
    by_file: dict[tuple[str, str], list[dict]] = {}
    for t in table["textures"]:
        by_file.setdefault((t["source"], t["file"]), []).append(t)
    done = []
    for (source, rel), textures in by_file.items():
        src = roots[source] / rel
        # The mods overlay replaces the whole file, so start from the copy the
        # game would load: the patch's if it has one, else the base game's.
        if source == "base" and (roots["patch"] / rel).exists():
            raise GlyphError(f"{rel} is also in the patch; the table needs updating")
        data = bytearray(src.read_bytes())
        for t in textures:
            n = t["width"] * t["height"] * 4
            chunk = bytes(data[t["offset"]:t["offset"] + n])
            if hashlib.sha256(chunk).hexdigest() != t["sha256"]:
                raise GlyphError(f"{t['name']} in {rel} does not match this game version")
            img = keycap(table["keys"][t["name"]], t["width"], t["height"], font_path)
            raw = img.transpose(Image.FLIP_TOP_BOTTOM).tobytes()
            data[t["offset"]:t["offset"] + n] = raw
            done.append(t["name"])
        out = Path(mods) / rel
        out.parent.mkdir(parents=True, exist_ok=True)
        tmp = out.with_suffix(out.suffix + ".tmp")
        tmp.write_bytes(data)
        tmp.replace(out)
    return done


UNITY_DIR = Path("Assets/Port/Resources/KipKeyGlyphs")


def unity_keycaps(project: Path, font_path: str) -> list[str]:
    """Draw one keycap PNG per prompt glyph into the Unity project. The game's PS4 textures are left
    alone; Port/Input/PortKeyHints.cs swaps them for these at run time while no gamepad is connected.
    Files are only rewritten when their bytes change."""
    import io
    table = json.loads(TABLE.read_text())
    sizes = {t["name"]: (t["width"], t["height"]) for t in table["textures"]}
    out_dir = Path(project) / UNITY_DIR
    out_dir.mkdir(parents=True, exist_ok=True)
    done = []
    for name, label in table["keys"].items():
        w, h = sizes.get(name, (210, 210))
        buf = io.BytesIO()
        keycap(label, w, h, font_path).save(buf, "PNG")
        dst = out_dir / f"{name}.png"
        if not dst.is_file() or dst.read_bytes() != buf.getvalue():
            dst.write_bytes(buf.getvalue())
        done.append(name)
    return done


def main(argv: list[str]) -> int:
    if len(argv) != 4:
        print(__doc__)
        return 2
    try:
        names = apply(Path(argv[0]), Path(argv[1]), Path(argv[2]), argv[3])
    except (GlyphError, OSError) as e:
        print(f"glyphs: {e}", file=sys.stderr)
        return 1
    print("replaced", ", ".join(names))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
