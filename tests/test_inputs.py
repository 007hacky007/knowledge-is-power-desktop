"""Packages as inputs: unpacked once to the folders the pipeline then reads."""
import os
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from pipeline import config, inputs


class PrepareTest(unittest.TestCase):
    def test_packages_are_unpacked_to_the_configured_folders(self):
        with tempfile.TemporaryDirectory() as d:
            work, calls = Path(d) / "work", []
            env = {"KIP_WORK_DIR": str(work), "KIP_BASE_DUMP": f"{d}/a.pkg", "KIP_PATCH_DUMP": f"{d}/b.PKG"}
            for v in ("KIP_BASE_DUMP", "KIP_PATCH_DUMP"):
                Path(env[v]).write_bytes(b"x")

            def unpack(pkg, out, scratch, log):
                calls.append(pkg.name)
                (out / "Media").mkdir(parents=True)

            info = inputs.GameInfo("t", "c", "1", "pkg", True)
            with mock.patch.object(inputs, "check_game", return_value=info), mock.patch.dict(os.environ, env):
                for _ in range(2):
                    inputs.prepare(work, os.environ, unpack=unpack, log=lambda *a: None)
                c = config.load(check=("base_dump", "patch_dump"))
            self.assertEqual(calls, ["a.pkg", "b.PKG"])
            self.assertEqual((c.base_dump, c.patch_dump), (work / "input" / "base", work / "input" / "update"))

    def test_folders_are_used_in_place(self):
        with mock.patch.dict(os.environ, {"KIP_BASE_DUMP": "/x/game"}):
            self.assertEqual(config.load(check=()).base_dump, Path("/x/game"))


if __name__ == "__main__":
    unittest.main()
