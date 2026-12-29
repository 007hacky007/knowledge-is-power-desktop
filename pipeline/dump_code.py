"""Read the names of the game's types, fields and methods from the player's own copy with Il2CppDumper.

The output (work/il2cpp: DummyDll and more) holds signatures only, no code. AssetRipper needs it to read the game's
components, and native/rebuild/skeleton makes the empty placeholder classes from it. Il2CppDumper (MIT) is built from
pinned source with two small fixes: this game's metadata has repeated and zeroed entries, which stop the original.
CLI: python3 -m pipeline.dump_code
"""
from __future__ import annotations

import json
import os
import shutil
import subprocess
from pathlib import Path

from pipeline import tools

MODULE = Path("Media/Modules/Il2CppUserAssemblies.prx")
METADATA = Path("Media/Metadata/global-metadata.dat")
MARKER = ".dump-complete"
FIXES = [
    ("fieldDefaultValues.ToDictionary(x => x.fieldIndex)",
     "fieldDefaultValues.GroupBy(x => x.fieldIndex).ToDictionary(g => g.Key, g => g.First())"),
    ("parameterDefaultValues.ToDictionary(x => x.parameterIndex)",
     "parameterDefaultValues.GroupBy(x => x.parameterIndex).ToDictionary(g => g.Key, g => g.First())"),
    ("var usage = GetEncodedIndexType(metadataUsagePair.encodedSourceIndex);",
     "var usage = GetEncodedIndexType(metadataUsagePair.encodedSourceIndex); if (usage < 1 || usage > 6) continue;"),
]


class DumpError(Exception):
    pass


def patch(text: str) -> str:
    for old, new in FIXES:
        if new in text:
            continue
        if text.count(old) != 1:
            raise DumpError(f"Il2CppDumper source changed: {old}")
        text = text.replace(old, new)
    return text


def dumper(work_dir: Path) -> Path:
    """Il2CppDumper.dll, built once."""
    root = tools.ensure("il2cppdumper-src", work_dir)
    project = next(root.glob("*/Il2CppDumper/Il2CppDumper.csproj"))
    dll = project.parent / "bin" / "Release" / "net8.0" / "Il2CppDumper.dll"
    if dll.is_file():
        return dll
    src = project.parent / "Il2Cpp" / "Metadata.cs"
    src.write_text(patch(src.read_text(encoding="utf-8-sig")), encoding="utf-8")
    cfg = project.parent / "config.json"
    d = json.loads(cfg.read_text(encoding="utf-8-sig"))
    d["RequireAnyKey"] = False  # the prompt fails without a console
    cfg.write_text(json.dumps(d, indent=2))
    r = subprocess.run(["dotnet", "build", str(project), "-c", "Release", "-f", "net8.0", "--nologo"],
                       capture_output=True, text=True)
    if r.returncode != 0 or not dll.is_file():
        raise DumpError(f"Il2CppDumper did not build: {(r.stdout + r.stderr)[-1500:]}")
    return dll


def run(game: Path, out: Path, work_dir: Path) -> Path:
    """game: folder with Media/ of the updated game. Returns the DummyDll folder."""
    module, metadata = Path(game) / MODULE, Path(game) / METADATA
    for p in (module, metadata):
        if not p.is_file():
            raise DumpError(f"not found: {p}")
    key = ":".join(str(p.stat().st_size) for p in (module, metadata))
    mark = Path(out) / MARKER
    if mark.is_file() and mark.read_text() == key:
        return Path(out) / "DummyDll"
    if module.read_bytes()[:4] != b"\x7fELF":
        raise DumpError(f"{module.name} is still encrypted: this is not a decrypted backup")
    dll = dumper(work_dir)
    tmp = Path(out).with_name(Path(out).name + ".tmp")
    for d in (tmp, Path(out)):
        if d.exists():
            shutil.rmtree(d)
    tmp.mkdir(parents=True)
    # 0: go on, although the module looks like a memory dump to the tool
    r = subprocess.run(["dotnet", str(dll), str(module), str(metadata), str(tmp)], input="0\n", capture_output=True,
                       text=True, env=dict(os.environ, DOTNET_ROLL_FORWARD="Major"))
    if r.returncode != 0 or not (tmp / "DummyDll" / "Assembly-CSharp.dll").is_file():
        raise DumpError(f"Il2CppDumper failed ({r.returncode}): {(r.stdout + r.stderr)[-1500:]}")
    tmp.rename(out)
    mark.write_text(key)
    return Path(out) / "DummyDll"


def main() -> None:
    from pipeline import config
    c = config.load(check=("patch_dump",))
    print(run(c.patch_dump, c.work_dir / "il2cpp", c.work_dir))


if __name__ == "__main__":
    main()
