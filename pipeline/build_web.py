"""Build the phone page into work/web-dist: our page source plus the app's art, fonts, sounds and texts.

CLI: python3 -m pipeline.build_web [--out DIR] [--no-art] [--no-sounds]

The page source comes from web/ (committed). The art, fonts, sounds and localisation come from the
owner's own app export (<work>/export/app/ExportedProject/Assets) and are only ever written to the
build output, never to the repository. Without the export (or with --no-art) the output is the
neutral page. The page reads art/manifest.json and i18n/index.json (format below).

art/manifest.json (schema 1):
  atlas      the shared NGUI atlas: image, width, height, sprites {name: {x, y, w, h, border, padding}}
             (x, y from the top of the atlas, border [left, right, top, bottom] in atlas pixels)
  atlases    the other atlases by key (glitter, argb, versatile, additive), same shape plus "mode":
             "mask" (alpha only, the page tints it) or "colour" (own colours, the page multiplies)
  ui         single images (sunburst band, look-at-TV icon)
  avatars    {AVATAR_ID: {plain, outline, glitter, winner, loser}} for the eight characters
  masks      {AVATAR_ID: path} the selfie masks (pipeline/build_masks.py)
  liveCamera https address of a copy of live.html, for the live camera with the mask (--live-camera)
  doors      [{door, glitter}] for the category tiles (door_01 .. door_10)
  logos      {code: path} localised main logos
  fonts      {role: path}: heading/body/text (the app font Museo Cyrl 700), slab, arabic
  sounds     {EVENT: path} from SoundData.json
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import shutil
import struct
import sys
from pathlib import Path

from pipeline import build_masks, tools, web_common

# (key, atlas file name, tint mode). The shared atlas keeps the legacy top-level "atlas" field.
ATLASES = [
    ("shared", "GUISharedNewAtlas", "mask"),
    ("glitter", "GUIKipGlitter", "colour"),
    ("argb", "GUIKipARGB", "colour"),
    ("versatile", "GUIKipVersatile", "colour"),
    ("additive", "GUIAdditive", "mask"),
]
# Phones give a live camera only to https pages: the address of a public copy of live.html ("" = none).
LIVE_CAMERA = "https://007hacky007.github.io/knowledge-is-power-desktop/live.html"
UI_FILES = [
    ("sunburst", "sunburstBand"),
    ("lookAtTv", "iconLookAtTv"),
]
# Page avatar id -> file name part (the scene calls GOFF "GothPrincess" and LOVER "Lover")
AVATAR_FILES = {
    "COWGIRL": "Cowgirl", "GOFF": "Princess", "HOTDOGMAN": "HotDog", "LOVER": "SkullLady",
    "MOUNTAINEER": "Mountaineer", "SCIENTIST": "Scientist", "SPACEMAN": "Spaceman", "MAGICIAN": "Wizard",
}
AVATAR_KINDS = [
    ("plain", "avatarNoOutline_{}"), ("outline", "avatarWithOutline_{}"), ("glitter", "avatarGlitterOutline_{}"),
    ("winner", "winnerAvatar_{}"), ("loser", "loserAvatar_{}"),
]
DOOR_COUNT = 10
FONT_ROLES = {
    "museo cyrl 700": ("heading", "body", "text"),
    "caeciliaet-bold": ("slab",),
    "fedrasansarabicar+lt-medium": ("arabic",),
}
NO_CACHE = ["/", "/index.html", "/sw.js", "/precache.json", "/manifest.webmanifest"]
NOT_PRECACHED = {"precache.json", "sw.js", "_headers"}
ON_DEMAND = ("vendor/", "art/masks/")  # big, and only for the selfie


class BuildError(Exception):
    pass


# ---------------------------------------------------------------- parsing helpers

def lenient_json(text: str):
    """JSON with trailing commas and // or /* */ comments (the app's data files)."""
    out = []
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        if c == '"':
            j = i + 1
            while j < n and text[j] != '"':
                j += 2 if text[j] == "\\" else 1
            out.append(text[i:j + 1])
            i = j + 1
        elif text.startswith("//", i):
            j = text.find("\n", i)
            i = n if j < 0 else j
        elif text.startswith("/*", i):
            j = text.find("*/", i + 2)
            i = n if j < 0 else j + 2
        elif c == ",":
            j = i + 1
            while j < n and text[j] in " \t\r\n":
                j += 1
            if j < n and text[j] in "}]":
                i += 1
            else:
                out.append(c)
                i += 1
        else:
            out.append(c)
            i += 1
    return json.loads("".join(out).lstrip("\ufeff"))


SPRITE_START = re.compile(r"^\s*- name:\s*(.*?)\s*$")
SPRITE_FIELD = re.compile(r"^\s*([A-Za-z]+):\s*(-?\d+)\s*$")


def parse_atlas_prefab(text: str) -> dict:
    """NGUI atlas sprite list (mSprites) -> {name: {x, y, w, h, border, padding}}."""
    sprites: dict = {}
    cur = None
    list_indent = None
    for line in text.splitlines():
        stripped = line.strip()
        if not stripped:
            continue
        indent = len(line) - len(line.lstrip(" "))
        if list_indent is None:
            if stripped == "mSprites:":
                list_indent = indent
            continue
        if indent < list_indent or (indent == list_indent and not stripped.startswith("- ")):
            break
        m = SPRITE_START.match(line)
        if m and indent == list_indent:
            cur = {"name": m.group(1).strip("'\"")}
            sprites[cur["name"]] = cur
            continue
        f = SPRITE_FIELD.match(line)
        if f and cur is not None:
            cur[f.group(1)] = int(f.group(2))
    result = {}
    for name, s in sprites.items():
        if not all(k in s for k in ("x", "y", "width", "height")):
            continue
        result[name] = {
            "x": s["x"], "y": s["y"], "w": s["width"], "h": s["height"],
            "border": [s.get("borderLeft", 0), s.get("borderRight", 0), s.get("borderTop", 0), s.get("borderBottom", 0)],
            "padding": [s.get("paddingLeft", 0), s.get("paddingRight", 0), s.get("paddingTop", 0), s.get("paddingBottom", 0)],
        }
    return result


def png_size(path: Path) -> tuple[int, int] | None:
    with open(path, "rb") as f:
        head = f.read(24)
    if len(head) < 24 or head[:8] != b"\x89PNG\r\n\x1a\n" or head[12:16] != b"IHDR":
        return None
    return struct.unpack(">II", head[16:24])


def parse_loc(data: bytes) -> dict:
    """appText_<code>.loc.loc: header line, then key<TAB>text lines (split at the first tab)."""
    text = data.decode("utf-8-sig", errors="replace")
    result = {}
    for i, line in enumerate(text.splitlines()):
        if i == 0:
            continue
        line = line.rstrip("\r")
        if "\t" not in line:
            continue
        key, value = line.split("\t", 1)
        key = key.strip()
        if key:
            result[key] = value
    return result


def find_ci(directory: Path, name: str) -> Path | None:
    """File `name` in `directory`, matched case-insensitively (Unity resource paths)."""
    if not directory.is_dir():
        return None
    low = name.lower()
    found = None
    for p in sorted(directory.iterdir()):
        if p.name == name and p.is_file():
            return p
        if found is None and p.name.lower() == low and p.is_file():
            found = p
    return found


# ---------------------------------------------------------------- build steps

class _Builder:
    def __init__(self, assets: Path, tmp: Path, warn):
        self.assets = assets
        self.tmp = tmp
        self.warn = warn
        self._copied: dict[Path, str] = {}

    def copy(self, src: Path | None, rel: str, what: str) -> str | None:
        if src is None or not src.is_file():
            self.warn(f"missing art: {what}")
            return None
        done = self._copied.get(src)
        if done:
            return done
        dst = self.tmp / rel
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
        self._copied[src] = rel
        return rel

    def _atlas(self, name: str, mode: str, rel: str) -> dict | None:
        png = self.assets / "Texture2D" / f"{name}.png"
        prefab = self.assets / "GameObject" / f"{name}.prefab"
        if not (png.is_file() and prefab.is_file()):
            self.warn(f"missing art: {name}.png or {name}.prefab (atlas skipped)")
            return None
        got = self.copy(png, rel, f"Texture2D/{name}.png")
        size = png_size(png) or (0, 0)
        return {"image": got, "width": size[0], "height": size[1], "mode": mode,
                "sprites": parse_atlas_prefab(prefab.read_text(encoding="utf-8", errors="replace"))}

    def art(self, sounds: bool) -> dict:
        a = self.assets
        tex = a / "Texture2D"
        manifest: dict = {"schema": 1}

        atlases = {}
        for key, name, mode in ATLASES:
            atlas = self._atlas(name, mode, f"art/gui/{key}.png")
            if not atlas:
                continue
            if key == "shared":
                manifest["atlas"] = {k: v for k, v in atlas.items() if k != "mode"}
            else:
                atlases[key] = atlas
        manifest["atlases"] = atlases

        ui: dict = {}
        for key, name in UI_FILES:
            rel = self.copy(find_ci(tex, name + ".png"), f"art/ui/{name}.png", f"Texture2D/{name}.png")
            if rel:
                ui[key] = rel
        manifest["ui"] = ui

        manifest["avatars"] = self.avatars()
        manifest["doors"] = self.doors()
        manifest["masks"] = self.masks()

        logos = {}
        logo_dir = a / "Resources" / "localisedlogoimages"
        if logo_dir.is_dir():
            for p in sorted(logo_dir.glob("mainLogo_*.png")):
                code = p.stem[len("mainLogo_"):]
                logos[code] = self.copy(p, f"art/logos/{p.name}", p.name)
        else:
            self.warn("missing art: Resources/localisedlogoimages")
        manifest["logos"] = logos

        fonts = {}
        font_dir = a / "Font"
        if font_dir.is_dir():
            for p in sorted(font_dir.iterdir()):
                if p.suffix.lower() not in (".otf", ".ttf") or not p.is_file():
                    continue
                roles = FONT_ROLES.get(p.stem.lower())
                if not roles:
                    continue
                rel = self.copy(p, f"art/fonts/{p.name}", p.name)
                for role in roles:
                    fonts[role] = rel
        else:
            self.warn("missing art: Font folder")
        manifest["fonts"] = fonts

        if sounds:
            manifest["sounds"] = self.sounds()
        return manifest

    def avatars(self) -> dict:
        base = self.assets / "Resources" / "controlledimages" / "avatars"
        result = {}
        for aid, part in AVATAR_FILES.items():
            entry = {}
            for kind, pattern in AVATAR_KINDS:
                fname = pattern.format(part) + ".png"
                rel = self.copy(find_ci(base, fname), f"art/avatars/{fname}", f"controlledimages/avatars/{fname}")
                if rel:
                    entry[kind] = rel
            if entry:
                result[aid] = entry
        return result

    def masks(self) -> dict:
        if not (self.assets / "GameObject" / "CowgirlHat.prefab").is_file():
            self.warn("missing art: the selfie masks")
            return {}

        def write(rel: str, data: bytes) -> str:
            (self.tmp / rel).parent.mkdir(parents=True, exist_ok=True)
            (self.tmp / rel).write_bytes(data)
            return rel
        return build_masks.build(self.assets, self.copy, write)

    def doors(self) -> list:
        base = self.assets / "Resources" / "controlledimages" / "doors"
        result = []
        for i in range(1, DOOR_COUNT + 1):
            entry = {}
            for kind, pattern in (("door", "door_{:02d}.png"), ("glitter", "door_glitter_{:02d}.png")):
                fname = pattern.format(i)
                rel = self.copy(find_ci(base, fname), f"art/doors/{fname}", f"controlledimages/doors/{fname}")
                if rel:
                    entry[kind] = rel
            result.append(entry)
        return result

    def _json(self, rel: str):
        p = self.assets / rel
        if not p.is_file():
            self.warn(f"missing art: {rel}")
            return None
        try:
            return lenient_json(p.read_text(encoding="utf-8-sig"))
        except ValueError as e:
            self.warn(f"cannot parse {rel}: {e}")
            return None

    def _find_sound(self, sound_dir: Path, sound_path: str, index: dict) -> Path | None:
        cur = sound_dir
        parts = sound_path.replace("\\", "/").split("/")
        for i, part in enumerate(parts):
            if i == len(parts) - 1:
                nxt = find_ci(cur, part + ".ogg")
                if nxt is None:
                    # a folder of variants (name_01.ogg, name_02.ogg): the app picks one at random, use the first
                    variants = _dir_ci(cur, part)
                    found = sorted(variants.glob("*.ogg")) if variants else []
                    nxt = found[0] if found else None
            else:
                nxt = _dir_ci(cur, part)
            if nxt is None:
                return index.get(parts[-1].lower())
            cur = nxt
        return cur if cur.is_file() else None

    def sounds(self) -> dict:
        data = self._json("Resources/audio/SoundData.json")
        sound_dir = self.assets / "Resources" / "audio" / "sounds"
        index = {}
        if sound_dir.is_dir():
            for p in sorted(sound_dir.rglob("*.ogg")):
                index.setdefault(p.stem.lower(), p)
        result = {}
        for s in (data or {}).get("sounds", []):
            event, path = s.get("soundEvent"), s.get("soundPath")
            if not event or not path or event in result or event.startswith("TEST_"):
                continue
            if s.get("type") == "LOOPING":
                continue
            src = self._find_sound(sound_dir, path, index)
            stem = path.replace("\\", "/").rsplit("/", 1)[-1]
            rel = self.copy(src, f"art/sounds/{src.name if src else stem + '.ogg'}", f"sounds/{path}.ogg")
            if rel:
                result[event] = rel
        return result

    def i18n(self) -> bool:
        loc_dir = self.assets / "Resources" / "localisation"
        if not loc_dir.is_dir():
            self.warn("missing localisation: Resources/localisation (built-in English only)")
            return False
        languages = {}
        for p in sorted(loc_dir.glob("appText_*.loc.loc")):
            code = p.name[len("appText_"):-len(".loc.loc")]
            if not code or code.upper().startswith("DBG"):
                continue
            table = parse_loc(p.read_bytes())
            _write_json(self.tmp / "i18n" / f"{code}.json", table)
            languages[code] = f"i18n/{code}.json"
        if not languages:
            self.warn("missing localisation: no appText_*.loc.loc files")
            return False
        _write_json(self.tmp / "i18n" / "index.json", {"default": "en", "languages": languages})
        return True


def _dir_ci(directory: Path, name: str) -> Path | None:
    if not directory.is_dir():
        return None
    low = name.lower()
    for p in sorted(directory.iterdir()):
        if p.is_dir() and p.name.lower() == low:
            return p
    return None


def _write_json(path: Path, data, indent=None):
    path.parent.mkdir(parents=True, exist_ok=True)
    text = json.dumps(data, ensure_ascii=False, sort_keys=True, indent=indent,
                      separators=(",", ": ") if indent else (",", ":"))
    path.write_text(text + "\n", encoding="utf-8")


def copy_web(web: Path, dst: Path) -> None:
    for p in sorted(web.rglob("*")):
        rel = p.relative_to(web)
        parts = rel.parts
        if parts[0] == "test" or any(part.startswith(".") for part in parts):
            continue
        if p.is_dir():
            continue
        if p.suffix.lower() == ".md":
            continue
        target = dst / rel
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(p, target)


def copy_face_finder(dst: Path, work: Path) -> None:
    """vendor/face: MediaPipe's face landmarks (Apache-2.0), run by the phone itself (js/camera/face-finder.js)."""
    package = tools.ensure("face-finder", work) / "package"
    out = dst / "vendor" / "face"
    out.mkdir(parents=True)
    for name in ("vision_bundle.mjs", "wasm/vision_wasm_internal.js", "wasm/vision_wasm_internal.wasm", "LICENSE", "NOTICE"):
        shutil.copyfile(package / name, out / Path(name).name)
    shutil.copyfile(tools.ensure("face-model", work) / "face_landmarker.task", out / "face_landmarker.task")


def output_files(root: Path) -> list[str]:
    return sorted(p.relative_to(root).as_posix() for p in root.rglob("*") if p.is_file())


def write_precache(root: Path) -> dict:
    listed = [f for f in output_files(root) if f not in NOT_PRECACHED]
    files = [f for f in listed if not f.startswith(ON_DEMAND)]
    h = hashlib.sha256()
    for f in listed:
        h.update(f"{f}\t{hashlib.sha256((root / f).read_bytes()).hexdigest()}\n".encode("utf-8"))
    data = {"version": h.hexdigest()[:16], "files": files}
    (root / "precache.json").write_text(json.dumps(data, indent=1) + "\n", encoding="utf-8")
    return data


def write_headers(root: Path) -> None:
    lines = []
    for p in NO_CACHE:
        lines.append(f"{p}\n  Cache-Control: no-cache\n")
    (root / "_headers").write_text("".join(lines), encoding="utf-8")


def build(web: Path, out: Path, assets: Path | None = None, *, art: bool = True, sounds: bool = True,
          warn=None, face_finder: Path | None = None, live_camera: str = "") -> dict:
    """Build into <out>.tmp and replace <out>. Returns {"mode", "files", "version", "warnings"}."""
    warnings: list[str] = []

    def _warn(msg):
        warnings.append(msg)
        if warn:
            warn(msg)

    web = Path(web)
    out = Path(out)
    if not (web / "index.html").is_file():
        raise BuildError(f"page source not found: {web / 'index.html'}")
    tmp = Path(str(out) + ".tmp")
    if tmp.exists():
        shutil.rmtree(tmp)
    tmp.mkdir(parents=True)
    try:
        copy_web(web, tmp)
        mode = "neutral"
        if not art:
            _warn("--no-art: building the neutral page")
        elif assets is None or not Path(assets).is_dir():
            _warn(f"no app export at {assets}: building the neutral page")
        else:
            b = _Builder(Path(assets), tmp, _warn)
            manifest = b.art(sounds)
            if live_camera:
                manifest["liveCamera"] = live_camera
            _write_json(tmp / "art" / "manifest.json", manifest, indent=1)
            b.i18n()
            mode = "art"
        if face_finder:
            copy_face_finder(tmp, face_finder)
        pre = write_precache(tmp)
        write_headers(tmp)
    except BaseException:
        shutil.rmtree(tmp, ignore_errors=True)
        raise
    old = Path(str(out) + ".old")
    if old.exists():
        shutil.rmtree(old)
    if out.exists():
        out.rename(old)
    tmp.rename(out)
    if old.exists():
        shutil.rmtree(old, ignore_errors=True)
    return {"mode": mode, "files": len(output_files(out)), "version": pre["version"], "warnings": warnings}


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(prog="python3 -m pipeline.build_web", description=__doc__.split("\n")[0])
    ap.add_argument("--out", type=Path, help="output folder (default <work>/web-dist)")
    ap.add_argument("--no-art", action="store_true", help="neutral page without the app's art and texts")
    ap.add_argument("--no-sounds", action="store_true", help="leave out the app's UI sounds")
    ap.add_argument("--live-camera", default=LIVE_CAMERA, metavar="URL", help="https address of a copy of live.html")
    ap.add_argument("--web", type=Path, default=web_common.WEB_SRC, help=argparse.SUPPRESS)
    args = ap.parse_args(argv)
    out = args.out or web_common.web_dist()
    try:
        res = build(args.web, out, web_common.app_assets(), art=not args.no_art, sounds=not args.no_sounds,
                    face_finder=web_common.work_dir(), live_camera=args.live_camera, warn=lambda m: print(f"warning: {m}", file=sys.stderr))
    except (BuildError, OSError) as e:
        print(f"build_web: {e}", file=sys.stderr)
        return 1
    print(f"built {res['mode']} page: {res['files']} files, version {res['version']}, "
          f"{len(res['warnings'])} warnings -> {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
