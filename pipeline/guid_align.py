"""Bind the scenes' and prefabs' script references to our skeleton scripts.

The game is IL2CPP, so AssetRipper exports every MonoScript as a decompiled stub .cs with its own
GUID (Assets/Scripts/<Assembly>/<Namespace as folders>/<Type>.cs, firstpass under Assets/Plugins).
Scenes, prefabs and assets refer to those GUIDs (`m_Script: {fileID: 11500000, guid: ...}`).
The stubs are thrown away; our skeleton scripts (native/rebuild/skeleton) take their place and
inherit the stub's .meta (GUID and execution order), matched by (assembly, namespace, type name).

The sister project (thats-you-ps4) aligns a fresh export to a table of GUIDs from a verified
export; here the export itself is the reference, so nothing is stored in the repository.

CLI: python3 -m pipeline.guid_align   -> writes work/reports/script-binding.json (the match table)
"""
from __future__ import annotations

import json
import os
import re
import sys
from collections import Counter
from pathlib import Path

GUID_LINE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
SCRIPT_REF = re.compile(r"m_Script: \{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: 3\}")
TEXT_EXT = (".unity", ".prefab", ".asset", ".controller", ".overrideController", ".playable", ".mask")
STUB_ROOTS = ("Scripts", "Plugins")  # under Assets; firstpass sits in Plugins


def key_of(asm: str, ns: str, typ: str) -> str:
    return f"{asm}|{ns}|{typ}"


def stub_scripts(assets: Path) -> dict[str, dict]:
    """Every exported stub script: key -> {guid, meta (text), stub (path under Assets)}."""
    out = {}
    for root in STUB_ROOTS:
        base = Path(assets) / root
        for dirpath, _dirs, files in os.walk(base):
            for f in files:
                if not f.endswith(".cs.meta"):
                    continue
                p = Path(dirpath) / f
                rel = p.relative_to(base).as_posix()[:-len(".cs.meta")]
                parts = rel.split("/")
                if len(parts) < 2 or "Properties" in parts[:-1]:
                    continue
                asm, ns, typ = parts[0], ".".join(parts[1:-1]), parts[-1]
                m = GUID_LINE.search(p.read_text())
                if m:
                    out[key_of(asm, ns, typ)] = {"guid": m.group(1), "meta": p.read_text(),
                                                 "stub": p.relative_to(assets).as_posix()[:-5]}
    return out


def skeleton_key(rel: str) -> str:
    """Key of a skeleton file '<Assembly>/<Namespace|_global>/<Type>.cs'."""
    parts = rel.split("/")
    asm, ns, typ = parts[0], "" if parts[1] == "_global" else ".".join(parts[1:-1]), parts[-1][:-3]
    if len(parts) == 2:  # file directly under the assembly
        ns = ""
    return key_of(asm, ns, typ)


def bind_table(assets: Path, script_files: list[str]) -> dict[str, str]:
    """Skeleton rel path ('<Assembly>/<ns>/<Type>.cs') -> .meta text of the stub with the same type."""
    stubs = stub_scripts(assets)
    table = {}
    for rel in script_files:
        s = stubs.get(skeleton_key(rel))
        if s:
            table[rel] = s["meta"]
    return table


def component_counts(assets: Path, stubs: dict[str, dict]) -> dict:
    """Count MonoBehaviour components in scenes, prefabs and other YAML assets by script GUID."""
    by_guid = {s["guid"]: k for k, s in stubs.items()}
    counts: dict[str, Counter] = {"scene": Counter(), "prefab": Counter(), "asset": Counter()}
    builtin = Counter()
    for dirpath, _dirs, files in os.walk(assets):
        if "StreamingAssets" in dirpath:
            continue
        for f in files:
            if not f.endswith(TEXT_EXT):
                continue
            kind = "scene" if f.endswith(".unity") else "prefab" if f.endswith(".prefab") else "asset"
            p = Path(dirpath) / f
            with open(p, "rb") as fh:
                if fh.read(5) != b"%YAML":
                    continue
            for fid, guid in SCRIPT_REF.findall(p.read_text(errors="replace")):
                k = by_guid.get(guid)
                if k:
                    counts[kind][k] += 1
                else:
                    builtin[(fid, guid)] += 1
    return {"by_kind": counts, "unmatched_refs": builtin}


def main(argv=None) -> int:
    from pipeline import config, scripts

    c = config.load()
    assets = c.work_dir / "export" / "game" / "ExportedProject" / "Assets"
    layout = scripts.collect(c)
    table = bind_table(assets, list(layout.script_rels()))
    stubs = stub_scripts(assets)
    out = c.work_dir / "reports" / "script-binding.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps({"stubs": len(stubs), "skeleton_files": len(layout.files), "bound": len(table),
                               "stubs_without_skeleton": sorted(set(stubs) - {skeleton_key(r) for r in table})},
                              indent=1))
    print(f"{len(stubs)} stub scripts, {len(layout.files)} skeleton scripts, {len(table)} bound -> {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
