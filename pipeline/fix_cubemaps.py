"""Restore the reflection probe and sky cubemaps as HDR (BC6H) cubemap assets with their prefiltered mips.

AssetRipper exports the PS4 BC6H cubemaps (class 89 in the Unity 5.6 serialized files) as 8-bit PNG strips: clipped
HDR, mip 0 only (Unity then box-filters the mips instead of using the prefiltered specular chain), and every
"ReflectionProbe-0*" export is a copy of the wrong cubemap. This step reads the original objects and their raw BC6H
data (128x128 probes with 8 mips, sky 256x256 with 1 mip, 6 faces, each face a full mip chain) from the .resS files and
writes native Unity Cubemap assets (Assets/Cubemap/<name>.asset) that keep the guid of the exported PNG, so every scene,
material and prefab reference (fileID 8900000) stays valid. The PNG and its meta are removed. Idempotent.

Names: KIP_Probe_01..03 and "LA canal SKY blurred" are unique objects. The per-scene "ReflectionProbe-0" bake exists
in 26 files (25 identical grey, 1 other); only LightingData stubs reference the exports, so all ReflectionProbe-0*
assets get the common one.

Usage: python3 -m pipeline.fix_cubemaps [--media DIR] [--project DIR]
"""
from __future__ import annotations

import argparse
import hashlib
import re
import struct
import sys
from collections import Counter
from pathlib import Path

from pipeline.config import REPO_ROOT
from pipeline.fix_textures import _object_table, _read_string

CUBEMAP = 89
FORMAT_BC6H = 24
BC_MIN_BLOCK = 16


def parse_cubemaps(media: Path) -> dict[str, list[dict]]:
    """name -> [{width, mips, filter, aniso, wrap, data}] for every BC6H cubemap with streamed data."""
    out: dict[str, list[dict]] = {}
    for p in sorted(Path(media).iterdir()):
        if not p.is_file() or p.suffix in (".resS", ".resource", ".dll"):
            continue
        head = p.read_bytes()[:12]
        if len(head) < 12 or struct.unpack(">I", head[8:12])[0] not in (15, 17):
            continue
        d = p.read_bytes()
        try:
            objs = list(_object_table(d))
        except (ValueError, struct.error):
            continue
        for cid, start, size in objs:
            if cid != CUBEMAP:
                continue
            b = d[start:start + size]
            name, q = _read_string(b, 0)
            w, _h, _full, fmt, mips = struct.unpack_from("<5i", b, q)
            if fmt != FORMAT_BC6H:
                continue
            q2 = (q + 22 + 3) & ~3
            _n, _dim, filt, aniso, _bias, wrap, _lm, _cs = struct.unpack_from("<iiiifiii", b, q2)
            k = next((k for k in range(q2, len(b) - 4)
                      if 5 < struct.unpack_from("<i", b, k)[0] < 80
                      and b[k + 4:k + 4 + struct.unpack_from("<i", b, k)[0]].endswith(b".resS")), None)
            if k is None:
                continue
            ln = struct.unpack_from("<i", b, k)[0]
            res = p.parent / b[k + 4:k + 4 + ln].decode()
            off, sz = struct.unpack_from("<II", b, k - 8)
            if not res.is_file():
                continue
            with open(res, "rb") as f:
                f.seek(off)
                data = f.read(sz)
            out.setdefault(name, []).append({"width": w, "mips": mips, "filter": filt, "aniso": aniso, "wrap": wrap,
                                             "data": data, "src": p.name})
    return out


def cubemap_yaml(name: str, c: dict) -> str:
    face = len(c["data"]) // 6
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!89 &8900000
Cubemap:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_ImageContentsHash:
    serializedVersion: 2
    Hash: 00000000000000000000000000000000
  m_IsAlphaChannelOptional: 0
  serializedVersion: 4
  m_Width: {c['width']}
  m_Height: {c['width']}
  m_CompleteImageSize: {face}
  m_MipsStripped: 0
  m_TextureFormat: {FORMAT_BC6H}
  m_MipCount: {c['mips']}
  m_IsReadable: 0
  m_IsPreProcessed: 0
  m_IgnoreMipmapLimit: 0
  m_MipmapLimitGroupName: 
  m_StreamingMipmaps: 0
  m_StreamingMipmapsPriority: 0
  m_VTOnly: 0
  m_AlphaIsTransparency: 0
  m_ImageCount: 6
  m_TextureDimension: 4
  m_TextureSettings:
    serializedVersion: 2
    m_FilterMode: {c['filter']}
    m_Aniso: {c['aniso']}
    m_MipBias: 0
    m_WrapU: {c['wrap']}
    m_WrapV: {c['wrap']}
    m_WrapW: {c['wrap']}
  m_LightmapFormat: 0
  m_ColorSpace: 0
  m_PlatformBlob: 
  image data: {len(c['data'])}
  _typelessdata: {c['data'].hex()}
  m_StreamData:
    serializedVersion: 2
    offset: 0
    size: 0
    path: 
  m_SourceTextures:
""" + "  - {fileID: 0}\n" * 6


def retype_references(assets: Path, guids: set[str]) -> int:
    """References to an imported texture carry `type: 3`; a native asset needs `type: 2`, otherwise Unity does not resolve
    the PPtr (reflection probes ended up with a null custom cubemap, checked in the editor). Returns the files rewritten."""
    if not guids:
        return 0
    pat = re.compile(r"(guid: (?:%s), type: )3\b" % "|".join(sorted(guids)))
    n = 0
    for p in Path(assets).rglob("*"):
        if p.suffix not in (".unity", ".prefab", ".asset", ".mat", ".controller", ".anim") or not p.is_file():
            continue
        text = p.read_text(errors="surrogateescape")
        new = pat.sub(r"\g<1>2", text)
        if new != text:
            p.write_text(new, errors="surrogateescape")
            n += 1
    return n


META = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 8900000
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def pick(name: str, found: dict[str, list[dict]]) -> dict | None:
    if name in found:
        return found[name][0]
    if name == "Cubemap" and "" in found:  # the unnamed cubemap of level0 (AssetRipper names it Cubemap)
        return found[""][0]
    if name.startswith("ReflectionProbe-0") and "ReflectionProbe-0" in found:
        # the most common bake data (the others are one-offs of single scenes)
        groups = Counter(hashlib.md5(c["data"]).hexdigest() for c in found["ReflectionProbe-0"])
        top = groups.most_common(1)[0][0]
        return next(c for c in found["ReflectionProbe-0"] if hashlib.md5(c["data"]).hexdigest() == top)
    return None


def run(media: Path, project: Path) -> dict:
    cdir = Path(project) / "Assets" / "Cubemap"
    pngs = sorted(cdir.glob("*.png")) if cdir.is_dir() else []
    rep = {"converted": [], "skipped": [], "retyped_files": 0}
    guids: set[str] = set()
    if not pngs:
        return rep
    found = parse_cubemaps(media)
    for png in pngs:
        meta = png.with_name(png.name + ".meta")
        c = pick(png.stem, found)
        if c is None or not meta.is_file():
            rep["skipped"].append(png.name)
            continue
        guid = re.search(r"^guid: ([0-9a-f]+)", meta.read_text(), re.M).group(1)
        (cdir / f"{png.stem}.asset").write_text(cubemap_yaml(png.stem, c))
        (cdir / f"{png.stem}.asset.meta").write_text(META.format(guid=guid))
        png.unlink()
        meta.unlink()
        rep["converted"].append(png.stem)
        guids.add(guid)
    rep["retyped_files"] = retype_references(Path(project) / "Assets", guids)
    return rep


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--media", type=Path, default=REPO_ROOT / "work" / "merged" / "Media")
    ap.add_argument("--project", type=Path, default=REPO_ROOT / "work" / "project")
    a = ap.parse_args(argv)
    r = run(a.media, a.project)
    print(f"converted {len(r['converted'])}, skipped {r['skipped']}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
