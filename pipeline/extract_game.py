"""Export the merged game dump to a Unity project with AssetRipper.

The game is IL2CPP, so the dump has no managed assemblies and AssetRipper could not read any
MonoBehaviour. Il2CppDumper's DummyDll files (types and fields, no code) are cloned into
Media/Managed first; AssetRipper then deserializes every component and exports a .cs stub with a
GUID for every MonoScript. build_project replaces the stubs with our skeleton scripts.
"""
from __future__ import annotations

import hashlib
import json
import os
from pathlib import Path

from pipeline import assetripper, config
from pipeline.merge import _place_file

GAME_SETTINGS = {
    "IgnoreStreamingAssets": True,  # cloned from the merged dump instead
    "ScriptExportMode": "Decompiled",
    "ScriptContentLevel": "Level1",
    "ScriptLanguageVersion": "AutoSafe",
    "ShaderExportMode": "Decompile",
    "BundledAssetsExportMode": "DirectExport",
    "AudioExportFormat": "Default",
    "ImageExportFormat": "Png",
    "LightmapTextureExportFormat": "Yaml",
    "SpriteExportMode": "Yaml",
    "TextExportMode": "Parse",
    "PreferOriginalTextureExtension": True,
    "DefaultVersion": "0.0.0a0",
    "TargetVersion": "0.0.0a0",
}
SKIP_DUMMY = {"Il2CppDummyDll.dll"}


def install_managed(dummy: Path, media: Path) -> int:
    """Clone the DummyDlls into Media/Managed (what AssetRipper reads script types from)."""
    n = 0
    for dll in sorted(Path(dummy).glob("*.dll")):
        if dll.name in SKIP_DUMMY:
            continue
        dst = Path(media) / "Managed" / dll.name
        if not dst.exists():
            _place_file(dll, dst)
        n += 1
    return n


def clone_streaming_assets(media: Path, project: Path) -> int:
    src_root = Path(media) / "StreamingAssets"
    dst_root = Path(project) / "Assets" / "StreamingAssets"
    n = 0
    for dirpath, _dirs, files in os.walk(src_root):
        for name in files:
            src = Path(dirpath) / name
            dst = dst_root / src.relative_to(src_root)
            if not dst.exists():
                _place_file(src, dst)
            n += 1
    return n


def main() -> None:
    c = config.load()
    media = c.work_dir / "merged" / "Media"
    out = c.work_dir / "export" / "game"
    install_managed(c.dummy_dll, media)
    merged_manifest = (c.work_dir / "merged" / ".merge-manifest.json").read_text()
    key = hashlib.sha256((merged_manifest + json.dumps(GAME_SETTINGS, sort_keys=True)).encode()).hexdigest()
    assetripper.export(media, out, GAME_SETTINGS, exe=assetripper.default_exe(c.assetripper, c.work_dir), key=key)
    n = clone_streaming_assets(media, out / "ExportedProject")
    print(f"exported to {out}, {n} StreamingAssets files")


if __name__ == "__main__":
    main()
