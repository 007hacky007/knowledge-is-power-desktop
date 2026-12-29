"""Shaders of the native project (Phase C of docs/native-rebuild-plan.md).

AssetRipper exports every shader as a placeholder (`//DummyShaderTextExporter`) that renders pink. This step
rewrites the placeholders that have a local source, in place, so the placeholder's .meta (GUID) and path stay and
every material, scene and Resources lookup keeps resolving:

  1. TextMesh Pro shaders: from the 'TMP Essential Resources.unitypackage' of the editor's ugui package, matched by
     shader name, unchanged.
  2. Every other placeholder whose shader name is in native/rebuild/own-shaders/shared (from-scratch reimplementations
     first written for the sister project That's You!: glass and one UI shader), when that
     shader declares every property of the placeholder. Its Port*.cginc includes are copied next to
     Assets/Port/Shaders and the #include lines are rewritten to project-absolute paths.
  3. Unity built-in shaders need nothing here: the export already points those materials at the built-ins.

Nothing is downloaded. Before these, the shaders of native/rebuild/shaders (ported from the game) and
native/rebuild/own-shaders (the port's own) replace the placeholders of the same file name. Shaders without a source
stay placeholders and are listed in docs/shaders.md.

The step is idempotent: replaced files are no longer placeholders, so a second run only refreshes the .cginc copies.

CLI: python3 -m pipeline.shaders [--project work/project] [--doc]
  (no flag)  run the replacement on the project
  --doc      regenerate docs/shaders.md from the project (run after a replacement, no Unity needed)
"""
from __future__ import annotations

import io
import json
import os
import re
import shutil
import tarfile
from collections import Counter, defaultdict
from pathlib import Path

DUMMY = "DummyShaderTextExporter"
NAME = re.compile(r'^\s*Shader\s+"([^"]*)"', re.M)
PROP = re.compile(r"^\s*(_\w+)\s*\(", re.M)
INCLUDE = re.compile(r'^(\s*#include\s+")([^"]+)(")', re.M)
GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
PORT_DIR = "Assets/Port/Shaders"
TMP_PACKAGE = "Package Resources/TMP Essential Resources.unitypackage"  # in the editor's ugui package
TMP_PREFIX = "Assets/TextMesh Pro/Shaders/"
TMP_INCLUDES = ("TMPro_Properties.cginc", "TMPro.cginc", "TMPro_Mobile.cginc", "TMPro_Surface.cginc",
                "SDFFunctions.hlsl")


def shared_root() -> Path:
    from pipeline import config
    return config.REPO_ROOT / OWN_DIR / "shared"


# --------------------------------------------------------------------------------------------- classification

NGUI_NAMES = {"Unlit/Transparent Colored", "Unlit/Transparent Packed", "Unlit/Transparent Masked", "Unlit/Text",
              "Unlit/Premultiplied Colored", "Unlit/Transparent Colored (Packed) (TextureClip)"}
LIGHTSHAFT_NAMES = {"Hidden/Coord", "Hidden/Depth", "Hidden/DepthBreaks", "Hidden/Final Interpolation",
                    "Hidden/InterpolateAlongRays", "Hidden/Raymarch", "Hidden/Sample Positions", "Hidden/ColorFilter"}
IMAGE_EFFECTS_PREFIX = ("Hidden/Dof/", "Hidden/FXAA", "Hidden/NFAA", "Hidden/DLAA", "Hidden/SSAA")

ORIGINS = ["TextMesh Pro", "PostProcessing v1", "Particle Playground", "UBER", "Amplify Occlusion",
           "Unity built-in/Standard", "NGUI", "Ultimate Bloom", "Deluxe Tonemapper", "Cinematic Effects",
           "Standard Assets Image Effects", "Light Shafts", "Shader Forge (game's own)", "Splat (game's own)",
           "Other third-party", "Game's own / unknown"]


def origin_of(name: str) -> str:
    if name.startswith("TextMeshPro/"):
        return "TextMesh Pro"
    if name.startswith("Hidden/Post FX/"):
        return "PostProcessing v1"
    if name.startswith("Hidden/Amplify Occlusion/"):
        return "Amplify Occlusion"
    if name.startswith("UBER") or name.startswith("Hidden/UBER_"):
        return "UBER"
    if name.startswith("Hidden/Unlit/") or name in NGUI_NAMES:
        return "NGUI"
    if name.startswith("Hidden/Ultimate/"):
        return "Ultimate Bloom"
    if name.startswith("Hidden/Deluxe/"):
        return "Deluxe Tonemapper"
    if name.startswith("Hidden/DepthOfField/") or name == "Hidden/ScreenSpaceReflection":
        return "Cinematic Effects"
    if name in LIGHTSHAFT_NAMES:
        return "Light Shafts"
    if name.startswith(IMAGE_EFFECTS_PREFIX):
        return "Standard Assets Image Effects"
    if name.startswith("Shader Forge/") or name.startswith("Wish/"):
        return "Shader Forge (game's own)"
    if name.startswith("Splat/"):
        return "Splat (game's own)"
    if name.startswith(("Advanced Hair Shader Pack/", "Hidden/iRobi/", "iRobi/")):
        return "Other third-party"
    return "Game's own / unknown"


# --------------------------------------------------------------------------------------------- scanning

def read_guid(meta: Path) -> str:
    m = GUID.search(meta.read_text(errors="replace"))
    return m.group(1) if m else ""


def scan_project(project: Path) -> dict[str, dict]:
    """guid -> {path (rel to project), name, props, dummy}; skips Packages and Library."""
    out = {}
    assets = project / "Assets"
    for d, _dirs, files in os.walk(assets):
        for f in files:
            if not f.endswith(".shader"):
                continue
            p = Path(d) / f
            t = p.read_text(errors="replace")
            m = NAME.search(t)
            meta = p.with_name(p.name + ".meta")
            if not m or not meta.is_file():
                continue
            out[read_guid(meta)] = {"path": str(p.relative_to(project)), "name": m.group(1),
                                    "props": sorted(set(PROP.findall(t))), "dummy": DUMMY in t}
    return out


def tys_sources(root: Path) -> tuple[dict[str, list[Path]], dict[str, Path]]:
    """shader name -> ported files, and Port include basename -> path (both under root)."""
    shaders: dict[str, list[Path]] = defaultdict(list)
    incs: dict[str, Path] = {}
    if not root.is_dir():
        return shaders, incs
    for d, _dirs, files in os.walk(root):
        for f in sorted(files):
            p = Path(d) / f
            if f.endswith(".shader"):
                m = NAME.search(p.read_text(errors="replace"))
                if m:
                    shaders[m.group(1)].append(p)
            elif f.endswith((".cginc", ".hlsl")):
                incs[f] = p
    return shaders, incs


def tmp_sources(c=None) -> tuple[dict[str, str], dict[str, bytes]]:
    """TMP shader name -> text, and include file name -> bytes, from the Essential Resources unitypackage."""
    from pipeline import config, tmp_assets
    pkg = tmp_assets.package_dir((c or config.load()).unity_app) / TMP_PACKAGE
    shaders: dict[str, str] = {}
    incs: dict[str, bytes] = {}
    if not pkg.is_file():
        return shaders, incs
    with tarfile.open(pkg, "r:gz") as tf:
        entries: dict[str, dict[str, bytes]] = defaultdict(dict)
        for m in tf.getmembers():
            if m.isfile() and m.name.count("/") == 1 and m.name.split("/")[1] in ("asset", "pathname"):
                entries[m.name.split("/")[0]][m.name.split("/")[1]] = tf.extractfile(m).read()
    for e in entries.values():
        path = e.get("pathname", b"").decode().split("\n")[0].strip()
        if not path.startswith(TMP_PREFIX) or "asset" not in e:
            continue
        base = path[len(TMP_PREFIX):]
        if base.endswith(".shader"):
            t = e["asset"].decode(errors="replace")
            m = NAME.search(t)
            if m:
                shaders[m.group(1)] = t
        elif base in TMP_INCLUDES:
            incs[base] = e["asset"]
    return shaders, incs


# --------------------------------------------------------------------------------------------- replacement

def _write_if_changed(p: Path, data: bytes) -> bool:
    if p.is_file() and p.read_bytes() == data:
        return False
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_bytes(data)
    return True


def _closure(root: Path, start: str, incs: dict[str, Path]) -> list[Path]:
    """Include files (under the TYS root) that `start` pulls in, transitively, by basename."""
    seen: dict[str, Path] = {}
    todo = [start]
    while todo:
        base = todo.pop()
        p = incs.get(base)
        if p is None or base in seen:
            continue
        seen[base] = p
        todo += [Path(i).name for i in re.findall(r'#include\s+"([^"]+)"', p.read_text(errors="replace"))]
    return list(seen.values())


OWN_DIR = "native/rebuild/own-shaders"  # stand-ins for third-party shaders and shaders not derived from the game; win over the code repository's shaders


def install_kip(c, project: Path, log=print) -> int:
    """Hand-written shaders of the game's own (native/rebuild/shaders/*.shader) over the placeholders of the same
    file name; the placeholder's .meta (GUID) stays. KipSF.cginc goes to Assets/Port/Shaders/Kip."""
    from pipeline import config
    dirs = [config.code_dir() / "shaders", config.REPO_ROOT / OWN_DIR]
    n = 0
    top = {f.name: f for d in dirs if d.is_dir() for f in d.iterdir()}
    for _name, f in sorted(top.items()):
        if f.suffix == ".cginc":
            _write_if_changed(Path(project) / PORT_DIR / "Kip" / f.name, f.read_bytes())
        elif f.suffix == ".shader":
            dst = Path(project) / "Assets" / "Shader" / f.name
            if not dst.is_file() and not dst.with_name(dst.name + ".meta").is_file():
                log(f"shaders: {f.name} has no placeholder in the project, skipped")
                continue
            n += _write_if_changed(dst, f.read_bytes())
    # shaders that live in Assets/Resources (emptyshader, ign)
    res = {f.name: f for d in dirs for f in (d / "Resources").glob("*.shader")}
    if res:
        for _name, f in sorted(res.items()):
            dst = Path(project) / "Assets" / "Resources" / f.name
            if not dst.with_name(dst.name + ".meta").is_file():
                log(f"shaders: Resources/{f.name} has no placeholder in the project, skipped")
                continue
            n += _write_if_changed(dst, f.read_bytes())
    return n


POSTFX_DIR = "native/rebuild/thirdparty/PostProcessing-v1/Shaders"


def install_postfx(c, project: Path, log=print) -> int:
    """PostProcessing v1 (MIT, Unity Technologies; copy in native/rebuild/thirdparty/PostProcessing-v1) over the 14
    Hidden/Post FX placeholders by shader name, .meta GUIDs kept. The .cginc files go to Assets/Port/Shaders/PostFX and
    the includes are rewritten to project paths; EyeHistogram.compute replaces the exported stub ComputeShader asset."""
    from pipeline import config
    src = config.REPO_ROOT / POSTFX_DIR
    project = Path(project)
    if not src.is_dir():
        return 0
    incs = {f.name for f in src.iterdir() if f.suffix == ".cginc"}
    fix = lambda text: INCLUDE.sub(lambda m: m.group(1) + (f"{PORT_DIR}/PostFX/{Path(m.group(2)).name}"
                                                           if Path(m.group(2)).name in incs else m.group(2)) + m.group(3), text)
    n = 0
    for f in sorted(src.iterdir()):
        if f.suffix == ".cginc":
            n += _write_if_changed(project / PORT_DIR / "PostFX" / f.name, fix(f.read_text()).encode())
    by_name = {s["name"]: s for s in scan_project(project).values()}
    for f in sorted(src.glob("*.shader")):
        text = f.read_text()
        m = NAME.search(text)
        s = by_name.get(m.group(1)) if m else None
        if not s:
            log(f"shaders: {f.name} has no placeholder in the project, skipped")
            continue
        n += _write_if_changed(project / s["path"], fix(text).encode())
    stub = project / "Assets" / "Resources" / "shaders" / "EyeHistogram.asset"
    if stub.is_file() and "ComputeShader" in stub.read_text(errors="replace")[:400]:
        stub.unlink()
        meta = stub.with_name(stub.name + ".meta")
        if meta.is_file():
            meta.unlink()
    comp = src / "EyeHistogram.compute"
    if comp.is_file():
        n += _write_if_changed(project / "Assets" / "Resources" / "shaders" / comp.name, fix(comp.read_text()).encode())
    return n


def install(c, project: Path, log=print) -> dict:
    """Replace the placeholders that have a local source. Returns the counts."""
    project = Path(project)
    kip = install_kip(c, project, log)
    postfx = install_postfx(c, project, log)
    shaders = scan_project(project)
    tmp_shaders, tmp_incs = tmp_sources(c)
    root = shared_root()
    tys, tys_incs = tys_sources(root)
    counts = Counter()
    port = project / PORT_DIR
    skipped = []
    for guid, s in sorted(shaders.items(), key=lambda kv: kv[1]["path"]):
        # TMP shaders are rewritten every run: an older project may hold copies patched for another vertex layout
        if not s["dummy"] and s["name"] not in tmp_shaders:
            continue
        dst = project / s["path"]
        name = s["name"]
        text = None
        if name in tmp_shaders:
            text = INCLUDE.sub(lambda m: m.group(1) + (f"{PORT_DIR}/TMP/{Path(m.group(2)).name}"
                                                       if Path(m.group(2)).name in tmp_incs else m.group(2)) + m.group(3),
                               tmp_shaders[name])
            kind = "tmp"
        elif name in tys:
            src = tys[name][0]
            body = src.read_text(errors="replace")
            missing = sorted(set(s["props"]) - set(PROP.findall(body)))
            if missing:
                skipped.append((name, f"ported shader lacks properties {missing}"))
                continue
            if len(tys[name]) > 1:
                log(f"shaders: {name} has {len(tys[name])} ported copies, using {src}")

            def fix(m):
                base = Path(m.group(2)).name
                if base not in tys_incs:
                    return m.group(0)
                for inc in _closure(root, base, tys_incs):
                    rel = inc.relative_to(root)
                    _write_if_changed(port / rel, inc.read_bytes())
                    meta = inc.with_name(inc.name + ".meta")
                    if meta.is_file():
                        _write_if_changed(port / (str(rel) + ".meta"), meta.read_bytes())
                return m.group(1) + f"{PORT_DIR}/{tys_incs[base].relative_to(root).as_posix()}" + m.group(3)

            text = INCLUDE.sub(fix, body)
            kind = "tys"
        else:
            continue
        if _write_if_changed(dst, text.encode()):
            counts[kind] += 1
    for base, data in tmp_incs.items():
        _write_if_changed(port / "TMP" / base, data)
    for name, why in skipped:
        log(f"shaders: kept placeholder {name}: {why}")
    counts["kip"] = kip
    counts["postfx"] = postfx
    log(f"shaders: replaced {counts['tmp']} TMP + {counts['tys']} shared + {kip} by file name; "
        f"{sum(1 for s in scan_project(project).values() if s['dummy'])} placeholders remain")
    return dict(counts)


# --------------------------------------------------------------------------------------------- report

TEXT_EXT = (".unity", ".prefab", ".asset", ".controller", ".shadervariants")


def usage(project: Path, shaders: dict[str, dict]) -> dict[str, dict]:
    """guid -> {materials: [names], scenes: {scene: n}, other: [files]} (scenes via materials and direct refs)."""
    assets = project / "Assets"
    mat_shader: dict[str, str] = {}  # material guid -> shader guid
    mat_name: dict[str, str] = {}
    use = {g: {"materials": [], "scenes": Counter(), "other": set()} for g in shaders}
    for d, _dirs, files in os.walk(assets):
        for f in files:
            if f.endswith(".mat"):
                t = (Path(d) / f).read_text(errors="replace")
                m = re.search(r"m_Shader: \{fileID: 4800000, guid: ([0-9a-f]{32})", t)
                meta = Path(d) / (f + ".meta")
                if m and meta.is_file():
                    mg = read_guid(meta)
                    mat_shader[mg] = m.group(1)
                    mat_name[mg] = f[:-4]
                    if m.group(1) in use:
                        use[m.group(1)]["materials"].append(f[:-4])
    for d, _dirs, files in os.walk(assets):
        for f in files:
            if not f.endswith(TEXT_EXT):
                continue
            p = Path(d) / f
            guids = set(re.findall(r"guid: ([0-9a-f]{32})", p.read_text(errors="replace")))
            holder = f[:-6] if f.endswith(".unity") else f
            for g in guids:
                if g in use:
                    if f.endswith(".unity"):
                        use[g]["scenes"][holder] += 1
                    else:
                        use[g]["other"].add(str(p.relative_to(assets)))
                if g in mat_shader and mat_shader[g] in use:
                    sg = mat_shader[g]
                    if f.endswith(".unity"):
                        use[sg]["scenes"][holder] += 1
                    else:
                        use[sg]["other"].add(str(p.relative_to(assets)))
    return use


def status_of(s: dict, replaced_by: str | None, origin: str, used: bool) -> str:
    if not s["dummy"]:
        return f"replaced ({replaced_by})" if replaced_by else "real source"
    if origin in ("PostProcessing v1", "UBER", "Particle Playground", "Other third-party"):
        return "needs source"
    if origin in ("Shader Forge (game's own)", "Splat (game's own)", "Game's own / unknown"):
        return "hand-write" if used else "hand-write (unused)"
    return "needs source"


def write_doc(c, project: Path, out: Path) -> None:
    from pipeline import config
    project = Path(project)
    shaders = scan_project(project)
    use = usage(project, shaders)
    root = shared_root()
    tys, _ = tys_sources(root)
    tmp_shaders, _ = tmp_sources(c)
    rows = []
    for g, s in shaders.items():
        org = origin_of(s["name"])
        if not s["dummy"]:
            by = ("PostProcessing v1 (native/rebuild/thirdparty)" if org == "PostProcessing v1" else
                  "TMP Essential Resources" if s["name"] in tmp_shaders else
                  "own-shaders" if (config.REPO_ROOT / OWN_DIR / Path(s["path"]).name).is_file() else
                  "native/rebuild/shaders" if (config.code_dir() / "shaders" / Path(s["path"]).name).is_file()
                  else "own-shaders/shared")
        else:
            by = None
        rows.append((org, s["name"], s, g, by))
    rows.sort(key=lambda r: (ORIGINS.index(r[0]), r[1]))
    n_mat = sum(len(u["materials"]) for u in use.values())
    L = ["# Shaders (Phase C)", "",
         "Generated by `python3 -m pipeline.shaders --doc` from work/project; the replacement itself is "
         "`pipeline/shaders.py`, run from `prepare_project` in `pipeline/build_project.py`.", "",
         f"{len(shaders)} shader files in Assets (the plan's \"73\" counts only Assets/Shader; Assets/Resources holds 79 "
         f"more: NGUI, TMP, image effects). {n_mat} of 548 materials use one of them; the other 58 already point at "
         "Unity built-ins (Standard 46, Standard Specular 1, particles, ...) through the export, so no built-in "
         "remap is needed here (That's You! patch 025 has no work left in this project).", "",
         "Replacement sources: `TMP package` = TMP Essential Resources.unitypackage of the editor's ugui package "
         "(shaders and TMPro*.cginc, includes rewritten to Assets/Port/Shaders/TMP); `own-shaders/shared` = same-name shader "
         "from native/rebuild/own-shaders/shared with the same properties (cginc copied to Assets/Port/Shaders); "
         "`native/rebuild/shaders` and `own-shaders` = matched by file name. "
         "In both cases the placeholder's path and .meta GUID are kept.", "",
         "## Summary by origin", "", "| origin | shaders | materials | replaced | needs source | hand-write |",
         "|---|---|---|---|---|---|"]
    by_org = defaultdict(list)
    for r in rows:
        by_org[r[0]].append(r)
    for org in ORIGINS:
        rs = by_org.get(org, [])
        mats = sum(len(use[r[3]]["materials"]) for r in rs)
        rep = sum(1 for r in rs if not r[2]["dummy"])
        rem = [r for r in rs if r[2]["dummy"]]
        nsrc = sum(1 for r in rem if status_of(r[2], None, org, True) == "needs source")
        L.append(f"| {org} | {len(rs)} | {mats} | {rep} | {nsrc} | {len(rem) - nsrc} |")
    L += ["", "Particle Playground ships scripts only (Assets/Scripts/.../ParticlePlayground); its particles use "
          "built-in or the game's own shaders, so no Playground shader exists. Unity built-in/Standard: no placeholder "
          "shaders (see above).", "",
          "## All shaders", "", "| shader | origin | materials | replacement source | status |", "|---|---|---|---|---|"]
    for org, name, s, g, by in rows:
        st = status_of(s, by, org, bool(use[g]["materials"] or use[g]["scenes"] or use[g]["other"]))
        src = by or {"PostProcessing v1": "PostProcessing v1 source (not local)", "UBER": "UBER asset (not local)",
                     "Other third-party": "asset not local"}.get(org, "-")
        if not by and org in ("Shader Forge (game's own)", "Splat (game's own)", "Game's own / unknown"):
            src = "hand-written from PS4 screenshots"
        L.append(f"| {name} | {org} | {len(use[g]['materials'])} | {src} | {st} |")
    own = [r for r in rows if r[2]["dummy"] and r[0] in ("Shader Forge (game's own)", "Splat (game's own)",
                                                         "Game's own / unknown", "UBER", "Other third-party",
                                                         "PostProcessing v1")]
    L += ["", "## Still placeholders: where they are used", "",
          "Materials are .mat files under Assets/Material; scenes count both direct and through-material references; "
          "\"other\" is prefabs, assets and shader variant collections.", ""]
    for org, name, s, g, by in own:
        u = use[g]
        scenes = ", ".join(f"{k}" for k, _ in sorted(u["scenes"].items()))
        oth = [o for o in sorted(u["other"]) if "shadervariants" not in o]
        L.append(f"- `{name}` ({org}, {s['path'].split('/', 1)[1]}): {len(u['materials'])} materials"
                 + (f", scenes: {scenes}" if scenes else "") + (f", also: {', '.join(oth[:6])}" + (" ..." if len(oth) > 6 else "") if oth else "")
                 + ("" if u["materials"] or u["scenes"] or oth else " (unreferenced besides variant collections)"))
    out.write_text("\n".join(L) + "\n")


def main() -> None:
    import argparse
    from pipeline import config
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--project", type=Path)
    ap.add_argument("--doc", action="store_true", help="regenerate docs/shaders.md")
    a = ap.parse_args()
    c = config.load()
    project = a.project or c.work_dir / "project"
    if a.doc:
        write_doc(c, project, config.REPO_ROOT / "docs" / "shaders.md")
    else:
        install(c, project)


if __name__ == "__main__":
    main()
