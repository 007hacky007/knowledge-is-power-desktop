"""Build the small https camera page: python3 -m pipeline.camera_page --out DIR

It is live.html with the files it loads (web/js/camera/README.md, "Live camera"). It needs neither the game nor the
app and holds nothing of them. The workflow .github/workflows/camera-page.yml puts it on GitHub Pages.
"""
from __future__ import annotations

import argparse
import posixpath
import re
import shutil
import sys
from pathlib import Path

from pipeline import web_common
from pipeline.build_web import copy_face_finder

FILES = ["live.html", "css/live.css", "icons/icon.svg"]
SCRIPT = "js/live.js"
IMPORT = re.compile(r"^import [^;]*? from '(\.[^']+)'", re.M)


def scripts(web: Path) -> list[str]:
    """live.js and every module it imports, directly or not"""
    found, todo = [], [SCRIPT]
    while todo:
        f = todo.pop()
        if f not in found:
            found.append(f)
            todo += [posixpath.normpath(posixpath.join(posixpath.dirname(f), r)) for r in IMPORT.findall((web / f).read_text())]
    return sorted(found)


def build(web: Path, dst: Path, work: Path | None) -> None:
    """work: where the face finder is downloaded to (None = leave it out)"""
    if dst.exists() and any(dst.iterdir()):
        raise SystemExit(f"camera_page: {dst} is not empty")
    for f in FILES + scripts(web):
        (dst / f).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(web / f, dst / f)
    if work:
        copy_face_finder(dst, work)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(prog="python3 -m pipeline.camera_page", description=__doc__.split("\n")[0])
    ap.add_argument("--out", type=Path, required=True, help="new or empty folder")
    a = ap.parse_args(argv)
    build(web_common.WEB_SRC, a.out, web_common.work_dir())
    print(f"built the camera page -> {a.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
