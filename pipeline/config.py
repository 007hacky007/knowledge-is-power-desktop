"""Paths of the native rebuild pipeline; override the defaults with KIP_* variables."""
from __future__ import annotations

import os
import sys
from dataclasses import dataclass
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
HOME = Path.home()
WINDOWS = sys.platform == "win32"
UNITY = Path(os.environ.get("ProgramFiles", "C:/Program Files")) / "Unity/Hub/Editor/6000.6.10f1" if WINDOWS else \
    Path("/Applications/Unity/Hub/Editor/6000.6.10f1/Unity.app")


def code_dir() -> Path:
    """The folder with the code translated from the game (src/, shaders/): the code repository cloned next to this one,
    or native/rebuild in the repository where both are developed together."""
    if os.environ.get("KIP_CODE_DIR"):
        return Path(os.environ["KIP_CODE_DIR"]).expanduser().resolve()
    here = REPO_ROOT / "native" / "rebuild"
    return here if (here / "src").is_dir() else REPO_ROOT.parent / "knowledge-is-power-desktop-code"


def unity_app() -> Path:
    """Unity.app, or on Windows the folder of the editor version."""
    return _path("KIP_UNITY_EDITOR", UNITY)


def unity_resources(app: Path, windows: bool = WINDOWS) -> Path:
    return Path(app) / ("Editor/Data/Resources" if windows else "Contents/Resources")


def unity_scripting(app: Path, windows: bool = WINDOWS) -> Path:
    """The folder with Managed and UnityReferenceAssemblies."""
    if not windows:
        return Path(app) / "Contents/Resources/Scripting"
    data = Path(app) / "Editor/Data"
    return next((d for d in (data, data / "Resources/Scripting") if (d / "Managed").is_dir()), data)


class ConfigError(Exception):
    def __init__(self, key: str, message: str):
        super().__init__(f"config '{key}': {message}")
        self.key = key
        self.message = message


@dataclass(frozen=True)
class Config:
    base_dump: Path
    patch_dump: Path
    work_dir: Path
    unity_app: Path
    assetripper: Path | None  # AssetRipper.GUI.Free executable; None: download the pinned one
    dummy_dll: Path  # Il2CppDumper DummyDll folder (game code and third-party assemblies)

    @property
    def unity_editor(self) -> Path:
        return self.unity_app / ("Editor/Unity.exe" if WINDOWS else "Contents/MacOS/Unity")


def _path(var: str, default: Path) -> Path:
    return Path(os.environ.get(var, str(default))).expanduser()


def _dump(var: str, default: str, role: str) -> Path:
    """A dump folder; for a .pkg the folder pipeline.inputs.prepare unpacks it to."""
    p = _path(var, HOME / "Downloads" / default)
    return _path("KIP_WORK_DIR", REPO_ROOT / "work") / "input" / role if p.suffix.lower() == ".pkg" else p


def load(check: tuple[str, ...] | None = None) -> Config:
    """check: the inputs that must exist (default: all)."""
    c = Config(
        base_dump=_dump("KIP_BASE_DUMP", "CUSA09558", "base"),
        patch_dump=_dump("KIP_PATCH_DUMP", "CUSA09558-patch", "update"),
        work_dir=_path("KIP_WORK_DIR", REPO_ROOT / "work"),
        unity_app=unity_app(),
        assetripper=_path("KIP_ASSETRIPPER", Path()) if os.environ.get("KIP_ASSETRIPPER") else None,
        dummy_dll=_path("KIP_DUMMY_DLL", _path("KIP_WORK_DIR", REPO_ROOT / "work") / "il2cpp" / "DummyDll"),
    )
    for key, p, kind in (("base_dump", c.base_dump / "Media", "dir"), ("patch_dump", c.patch_dump / "Media", "dir"),
                         ("unity_editor", c.unity_editor, "file"), ("assetripper", c.assetripper, "file"),
                         ("dummy_dll", c.dummy_dll, "dir"), ("code", code_dir() / "src", "dir")):
        if p is None or (check is not None and key not in check):
            continue
        if not (p.is_dir() if kind == "dir" else p.is_file()):
            raise ConfigError(key, f"not found: {p}")
    return c
