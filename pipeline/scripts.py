"""Our scripts in the Unity project: skeleton overlaid with the translated sources.

Sources, in the order of precedence:
  native/rebuild/own/<Assembly>/<Namespace>/<Type>.cs     our own code (the port, stand-ins for third-party packages)
  native/rebuild/src/<Assembly>/<Namespace>/<Type>.cs     translated bodies, replace the skeleton file at the same path
  work/native/skeleton/<Assembly>/...                     skeleton of Assembly-CSharp and Assembly-CSharp-firstpass
  work/native/skeleton-3p/<Assembly>/...                  skeleton of the third-party assemblies (until real ones are used)
  work/native/skeleton/_compat, native/rebuild/skeleton/compat   Unity 5.6 types missing from Unity 6; compiled INTO the
                                                          two game assemblies (a source type wins over an imported one)

Layout in the project: Assembly-CSharp-firstpass in Assets/Plugins/<Assembly>/ (Unity builds Plugins separately, first),
Assembly-CSharp in Assets/Scripts/Assembly-CSharp/, each third-party assembly in Assets/Scripts/<Assembly>/ with an
.asmdef of the same name. Re-run sync() as translation proceeds: it only touches files whose content changed, keeps the
.meta files (GUIDs) of files that still exist, and removes files that are gone.
"""
from __future__ import annotations

import fnmatch
import json
import os
import re
from dataclasses import dataclass, field
from pathlib import Path

from pipeline.config import REPO_ROOT, Config, code_dir

SKELETON_ASSEMBLIES = ("Assembly-CSharp-firstpass", "Assembly-CSharp")
FIRSTPASS = "Assembly-CSharp-firstpass"
SRC = code_dir() / "src"
OWN = REPO_ROOT / "native" / "rebuild" / "own"  # our own code, wins over SRC; own/drop.txt lists skeleton files to leave out
COMPAT_HAND = REPO_ROOT / "native" / "rebuild" / "skeleton" / "compat"
SKIP = ("_AssemblyInfo.cs",)  # only grants InternalsVisibleTo("KipCheck")
THIRD_PARTY_ASMDEF = "KipThirdParty"
COMPAT_ASMDEF = "KipCompat"
# copied into every assembly (KipCompatExtensions is internal, so each assembly needs its own copy)
GUI_COMPAT = ("UnityEngine.GUIElement.cs", "UnityEngine.GUIText.cs", "UnityEngine.GUITexture.cs", "KipCompatExtensions.cs",
              "ProceduralMaterial.cs")
MANAGED_DIRS = ("Assets/Scripts", f"Assets/Plugins/{FIRSTPASS}")


@dataclass
class Layout:
    files: dict[str, Path] = field(default_factory=dict)  # '<Assembly>/<rel>.cs' -> source file
    asmdefs: dict[str, dict] = field(default_factory=dict)  # asmdef name -> content
    translated: set[str] = field(default_factory=set)
    third: set[str] = field(default_factory=set)  # third-party assembly names

    def script_rels(self):
        return (r for r in self.files if "/_compat/" not in r and not r.startswith(f"{COMPAT_ASMDEF}/"))


def dest(rel: str, third: set[str] = frozenset()) -> str:
    """Path under the project of a layout key."""
    asm, rest = rel.split("/", 1)
    if asm == FIRSTPASS:
        return f"Assets/Plugins/{asm}/{rest}"
    if asm == THIRD_PARTY_ASMDEF:
        return f"Assets/Scripts/ThirdParty/{rest}"
    if asm in third:
        return f"Assets/Scripts/ThirdParty/{asm}/{rest}"
    return f"Assets/Scripts/{asm}/{rest}"


def _asmdef(name: str, references: list[str]) -> dict:
    return {"name": name, "rootNamespace": "", "references": references, "includePlatforms": [],
            "excludePlatforms": [], "allowUnsafeCode": True, "overrideReferences": False, "precompiledReferences": [],
            "autoReferenced": True, "defineConstraints": [], "versionDefines": [], "noEngineReferences": False}


def _tree(root: Path, asm: str, into: dict[str, Path]) -> None:
    base = root / asm
    if not base.is_dir():
        return
    for dirpath, _d, names in os.walk(base):
        for n in names:
            if n.endswith(".cs") and n not in SKIP:
                p = Path(dirpath) / n
                into[f"{asm}/{p.relative_to(base).as_posix()}"] = p


def third_party(c: Config) -> list[str]:
    root = c.work_dir / "native" / "skeleton-3p"
    return sorted(d.name for d in root.iterdir() if d.is_dir() and not d.name.startswith("_")) if root.is_dir() else []


def collect(c: Config) -> Layout:
    sk, sk3 = c.work_dir / "native" / "skeleton", c.work_dir / "native" / "skeleton-3p"
    if not (sk / "Assembly-CSharp").is_dir():
        raise FileNotFoundError("no skeleton: run python3 native/rebuild/skeleton/skeleton.py all")
    lay = Layout()
    for asm in SKELETON_ASSEMBLIES:
        _tree(sk, asm, lay.files)
    lay.third = set(third_party(c))
    for asm in sorted(lay.third):
        _tree(sk3, asm, lay.files)
    lay.asmdefs[f"ThirdParty/{THIRD_PARTY_ASMDEF}"] = _asmdef(THIRD_PARTY_ASMDEF, ["UnityEngine.UI", COMPAT_ASMDEF])
    lay.asmdefs[f"{COMPAT_ASMDEF}/{COMPAT_ASMDEF}"] = _asmdef(COMPAT_ASMDEF, [])
    for asm in (*SKELETON_ASSEMBLIES, *third_party(c)):
        over: dict[str, Path] = {}
        _tree(SRC, asm, over)
        _tree(OWN, asm, over)
        for rel, p in over.items():
            lay.files[rel] = p
            lay.translated.add(rel)
    drop = OWN / "drop.txt"
    globs = [l.strip() for l in drop.read_text().splitlines() if l.strip() and l[0] != "#"] if drop.is_file() else []
    for rel in [r for r in lay.files if r not in lay.translated and any(fnmatch.fnmatchcase(r, g) for g in globs)]:
        del lay.files[rel]
    for d in (sk / "_compat", COMPAT_HAND):
        for p in sorted(d.glob("*.cs")) if d.is_dir() else []:
            if p.name in GUI_COMPAT:
                for asm in (*SKELETON_ASSEMBLIES, THIRD_PARTY_ASMDEF):
                    lay.files[f"{asm}/_compat/{p.name}"] = p
            else:
                lay.files[f"{COMPAT_ASMDEF}/{p.name}"] = p
    return lay


def neutralize_ctors(text: str) -> str:
    """Skeleton constructors are `{ throw null; }`. Unity runs a MonoBehaviour's constructor while importing and
    deserializing (thousands of NullReferenceExceptions in the log), so the project gets empty bodies instead.
    Classes only: a struct constructor must assign every field. Translated sources are left alone."""
    names = set(re.findall(r"\bclass\s+(\w+)", text))
    if not names:
        return text
    pat = re.compile(r"^(\s*(?:public|protected|internal|private)\s+(?:unsafe\s+)?(?:%s)\([^\n]*?\)(?: : (?:base|this)\([^\n]*\))?) \{ throw null; \}$"
                     % "|".join(map(re.escape, names)), re.M)
    return pat.sub(r"\1 { }", text)


def _source(rel: str, path: Path, lay: "Layout") -> bytes:
    data = path.read_bytes()
    if rel in lay.translated or "/_compat/" in rel or rel.startswith(f"{COMPAT_ASMDEF}/"):
        return data
    return neutralize_ctors(data.decode("utf-8").replace("\r\n", "\n")).encode("utf-8")  # skeletons made on Windows


def _write_if_changed(path: Path, data: bytes) -> bool:
    if path.is_file() and path.read_bytes() == data:
        return False
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return True


def sync(lay: Layout, project: Path, metas: dict[str, str] | None = None) -> dict:
    """Make Assets/Scripts and Assets/Plugins/Assembly-CSharp-firstpass equal to the layout.
    metas: layout key -> .meta text for files that have no .meta yet (the stub GUIDs)."""
    project, metas = Path(project), metas or {}
    want: dict[str, bytes] = {dest(r, lay.third): _source(r, p, lay) for r, p in lay.files.items()}
    for name, d in lay.asmdefs.items():
        want[f"Assets/Scripts/{name}.asmdef"] = (json.dumps(d, indent=4) + "\n").encode()
    by_dest = {dest(r, lay.third): r for r in lay.files}
    stats = {"written": 0, "removed": 0, "metas_written": 0, "files": len(lay.files)}
    for rel, data in want.items():
        if _write_if_changed(project / rel, data):
            stats["written"] += 1
        meta = project / (rel + ".meta")
        text = metas.get(by_dest.get(rel, ""))
        if text and not meta.exists():
            meta.write_text(text)
            stats["metas_written"] += 1
    keep = set(want) | {r + ".meta" for r in want}
    for top in MANAGED_DIRS:
        root = project / top
        if not root.is_dir():
            continue
        for dirpath, _d, names in os.walk(root, topdown=False):
            for n in names:
                p = Path(dirpath) / n
                rel = p.relative_to(project).as_posix()
                if rel not in keep and not (n.endswith(".meta") and (Path(dirpath) / n[:-5]).is_dir()):
                    p.unlink()
                    stats["removed"] += 1
            if Path(dirpath) != root and not any(Path(dirpath).iterdir()):
                Path(dirpath).rmdir()
    return stats
