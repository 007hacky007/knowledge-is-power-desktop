import re
import tempfile
import unittest
from pathlib import Path

from pipeline import build_web, camera_page, web_common


class CameraPageTest(unittest.TestCase):
    def test_every_loaded_file_is_there(self):
        with tempfile.TemporaryDirectory() as d:
            out = Path(d)
            camera_page.build(web_common.WEB_SRC, out, None)
            html = (out / "live.html").read_text()
            for ref in re.findall(r'(?:src|href)="([^"]+)"', html):
                self.assertTrue((out / ref).is_file(), ref)
            for js in out.rglob("*.js"):
                for ref in re.findall(r"^import [^;]*? from '([^']+)'", js.read_text(), re.M):
                    self.assertTrue((js.parent / ref).resolve().is_file(), f"{js.name}: {ref}")

    def test_an_existing_folder_is_not_overwritten(self):
        with tempfile.TemporaryDirectory() as d:
            (Path(d) / "x").write_text("x")
            with self.assertRaises(SystemExit):
                camera_page.build(web_common.WEB_SRC, Path(d), None)

    def test_the_page_offers_the_public_copy(self):
        self.assertRegex(build_web.LIVE_CAMERA, r"^https://[^/]+/.*live\.html$")


if __name__ == "__main__":
    unittest.main()
