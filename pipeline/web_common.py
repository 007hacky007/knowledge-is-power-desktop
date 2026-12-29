"""Shared paths for the phone page tooling (build, serve, screenshots)."""
from __future__ import annotations

import os
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
WEB_SRC = REPO_ROOT / "web"
WORK = Path(os.environ.get("KIP_WORK_DIR") or REPO_ROOT / "work").expanduser()
APP_ASSETS_REL = Path("export") / "app" / "ExportedProject" / "Assets"


def work_dir() -> Path:
    return WORK


def web_dist() -> Path:
    return work_dir() / "web-dist"


def app_assets() -> Path:
    return work_dir() / APP_ASSETS_REL


def is_within(child: Path, parent: Path) -> bool:
    try:
        Path(child).resolve().relative_to(Path(parent).resolve())
        return True
    except ValueError:
        return False
