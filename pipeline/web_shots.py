"""Screenshot every demo screen of the phone page in headless Chrome.

CLI: python3 -m pipeline.web_shots [--neutral] [--only TEXT] [--out DIR] [--size 390x844]

Serves work/web-dist (art mode) or web/ (--neutral), opens each #demo=<screen>[:<variant>] link and
saves work/web-shots/<name>.png (or web-shots-neutral). Uses the Chrome driver of pipeline.playthrough.
"""
from __future__ import annotations

import argparse
import functools
import tempfile
import threading
import time
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

from pipeline import playthrough, web_common

SCALE_JS = """(() => { const el = document.querySelector('.screen-host > *'); const m = el && /scale\\(([\\d.]+)\\)/.exec(el.style.transform || ''); return m ? Number(m[1]) : 1; })()"""
LINKS_JS = """[...document.querySelectorAll('a[href^="#demo="]')].map(a => a.getAttribute('href'))"""
TYPES = {".js": "text/javascript", ".mjs": "text/javascript", ".css": "text/css", ".json": "application/json",
         ".png": "image/png", ".otf": "font/otf", ".ttf": "font/ttf", ".ogg": "audio/ogg", ".svg": "image/svg+xml",
         ".webmanifest": "application/manifest+json", ".html": "text/html"}


class Handler(SimpleHTTPRequestHandler):
    extensions_map = {**SimpleHTTPRequestHandler.extensions_map, **TYPES}

    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def log_message(self, *a):
        pass


def serve(root: Path):
    server = ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Handler, directory=str(root)))
    threading.Thread(target=server.serve_forever, daemon=True).start()
    return server, f"http://127.0.0.1:{server.server_address[1]}/"


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(prog="python3 -m pipeline.web_shots")
    ap.add_argument("--neutral", action="store_true")
    ap.add_argument("--only")
    ap.add_argument("--out", type=Path)
    ap.add_argument("--size", default="844x390", help="viewport, default landscape; 390x844 shows the rotate prompt")
    a = ap.parse_args(argv)
    w, h = (int(v) for v in a.size.split("x"))
    root = web_common.WEB_SRC if a.neutral else web_common.web_dist()
    out = a.out or web_common.work_dir() / ("web-shots-neutral" if a.neutral else "web-shots")
    out.mkdir(parents=True, exist_ok=True)
    server, base = serve(root)
    tmp = Path(tempfile.mkdtemp(prefix="kip-shots-"))
    browser = playthrough.Browser(tmp, False, tmp / "none.y4m")
    n = 0
    try:
        page = browser.open_page(tmp / "console.log")
        page.s.send("Emulation.setDeviceMetricsOverride", {"width": w, "height": h, "deviceScaleFactor": 2, "mobile": True,
                    "screenWidth": w, "screenHeight": h, "screenOrientation": {"type": "portraitPrimary", "angle": 0}})
        page.navigate(base + "#demo")
        time.sleep(1.0)
        links = [x for x in page.evaluate(LINKS_JS) if not a.only or a.only in x]
        for link in links:
            page.navigate(base + link)
            time.sleep(1.2)
            name = link[len("#demo="):].replace(":", "_").replace("&overlay=", "+").replace("/", "-")
            page.screenshot(out / f"{name}.png")
            scale = page.evaluate(SCALE_JS)
            if scale and scale < 1:
                print(f"  note: {name} is scaled to {scale} to fit the height")
            n += 1
    finally:
        browser.close()
        server.shutdown()
    print(f"{n} screenshots -> {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
