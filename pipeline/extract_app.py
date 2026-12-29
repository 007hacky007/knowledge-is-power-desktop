"""Export the phone app (Knowledge is Power 1.5 for Android) with AssetRipper: python3 -m pipeline.extract_app APK

The phone page takes the art, fonts, sounds and texts of the app from <work>/export/app (pipeline.build_web), and the
keyboard prompts of the game use one of its fonts. Without the app both steps fall back to plain looks.
"""
from __future__ import annotations

import json
import shutil
import sys
import zipfile
from pathlib import Path

from pipeline import assetripper, config, inputs

APP_SETTINGS = {
    "ScriptExportMode": "Decompiled",
    "ScriptContentLevel": "Level2",
    "ShaderExportMode": "Decompile",
    "ImageExportFormat": "Png",
    "AudioExportFormat": "Default",
    "SpriteExportMode": "Yaml",
    "TextExportMode": "Parse",
    "PreferOriginalTextureExtension": True,
    "BundledAssetsExportMode": "DirectExport",
    "DefaultVersion": "0.0.0a0",
    "TargetVersion": "0.0.0a0",
}


def unzip(apk: Path, dest: Path) -> None:
    if dest.exists():
        shutil.rmtree(dest)
    with zipfile.ZipFile(apk) as z:
        for info in z.infolist():
            if not (dest / info.filename).resolve().is_relative_to(dest.resolve()):
                raise ValueError(f"unsafe path in the app: {info.filename}")
        z.extractall(dest)


def run(folder: Path, work_dir: Path, exe: list[str], key: str) -> Path:
    out = Path(work_dir) / "export" / "app"
    assetripper.export(folder, out, APP_SETTINGS, exe=exe, key=key + json.dumps(APP_SETTINGS, sort_keys=True))
    return out


def main(argv=None) -> int:
    argv = sys.argv[1:] if argv is None else argv
    if len(argv) != 1:
        print(__doc__)
        return 2
    apk = Path(argv[0]).expanduser()
    try:
        inputs.check_apk(apk)
    except inputs.InputError as e:
        print(e, file=sys.stderr)
        return 1
    c = config.load(check=("assetripper",))
    folder = c.work_dir / "apk"
    unzip(apk, folder)
    print("phone app exported to", run(folder, c.work_dir, assetripper.default_exe(c.assetripper, c.work_dir), inputs.APK_SHA256))
    return 0


if __name__ == "__main__":
    sys.exit(main())
