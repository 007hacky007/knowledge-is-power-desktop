"""Summarise the ERR entries of a run_native events.log: one row per (message, top stack frame) with count and first time.
CLI: python3 -m pipeline.native_errors [run-name|path/to/events.log] [--top 30]"""
from __future__ import annotations

import argparse
import re
import sys
from collections import OrderedDict
from pathlib import Path

from pipeline import config


def summarize(path: Path):
    rows: "OrderedDict[tuple, list]" = OrderedDict()
    lines = path.read_text(errors="replace").splitlines()
    i = 0
    while i < len(lines):
        if lines[i].startswith("ERR "):
            head = lines[i].split(" ", 2)
            t = head[1]
            msg = head[2][:160]
            frame = re.sub(r" \(at .*", "", lines[i + 1])[:140] if i + 1 < len(lines) else ""
            rows.setdefault((msg, frame), [0, t])[0] += 1
        i += 1
    return rows


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("run", nargs="?", default="latest")
    ap.add_argument("--top", type=int, default=30)
    a = ap.parse_args(argv)
    p = Path(a.run)
    if not p.is_file():
        p = config.load().work_dir / "runs" / "native" / a.run / "shots" / "events.log"
    rows = summarize(p)
    for (msg, frame), (n, t) in list(rows.items())[: a.top]:
        print(f"{n:6d}x first t={t}: {msg}\n         at {frame}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
