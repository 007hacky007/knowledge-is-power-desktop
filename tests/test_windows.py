import contextlib
import io
import tempfile
import unittest
from pathlib import Path
from unittest import mock

from pipeline import build_native, config, run_native, scripts


class Targets(unittest.TestCase):
    def test_every_target_has_a_library_and_a_build_method(self):
        source = (config.REPO_ROOT / "pipeline" / "unity_editor" / "KipBuild.cs").read_text(encoding="utf-8")
        for target in run_native.APPS:
            self.assertIn(run_native.LIBRARIES[target], build_native.INSTALL_REL)
            method = run_native.UNITY_TARGETS[target][1].split(".")[1]
            self.assertIn(f"public static void {method}()", source)

    def test_the_other_systems_game_is_only_built(self):
        other = "win" if run_native.host_target() == "mac" else "mac"
        with contextlib.redirect_stderr(io.StringIO()) as err, self.assertRaises(SystemExit):
            run_native.main(["--target", other])
        self.assertIn("--build-only", err.getvalue())


class UnityFolders(unittest.TestCase):
    def test_mac(self):
        app = Path("/x/Unity.app")
        self.assertEqual(config.unity_resources(app, windows=False), app / "Contents/Resources")
        self.assertEqual(config.unity_scripting(app, windows=False), app / "Contents/Resources/Scripting")

    def test_windows_finds_the_scripting_folder(self):
        for place in ("Editor/Data", "Editor/Data/Resources/Scripting"):
            with self.subTest(place), tempfile.TemporaryDirectory() as d:
                (Path(d) / place / "Managed").mkdir(parents=True)
                self.assertEqual(config.unity_scripting(Path(d), windows=True), Path(d) / place)


class Libraries(unittest.TestCase):
    def installed(self, results):
        built = []

        def build(platform, out):
            built.append(platform)
            return {"platform": platform, "status": results[platform], "message": "no compiler"}
        with tempfile.TemporaryDirectory() as d, mock.patch.object(build_native, "build", build), \
                mock.patch.object(build_native, "install", return_value={"missing": []}):
            build_native.ensure_installed(Path(d), Path(d), log=lambda *a: None)
        return built

    def test_both_are_built_and_a_missing_compiler_is_no_error(self):
        self.assertEqual(self.installed({"macos-arm64": "built", "win-x64": "skipped"}), ["macos-arm64", "win-x64"])


class LineEnds(unittest.TestCase):
    def test_empty_constructors_are_found_with_windows_line_ends(self):
        source = b"class A : UnityEngine.MonoBehaviour\n{\n\tpublic A() { throw null; }\n}\n"
        lay = mock.Mock(translated=set())
        with tempfile.TemporaryDirectory() as d:
            results = []
            for i, data in enumerate((source, source.replace(b"\n", b"\r\n"))):
                (Path(d) / f"{i}.cs").write_bytes(data)
                results.append(scripts._source("Assembly-CSharp/_global/A.cs", Path(d) / f"{i}.cs", lay))
        self.assertNotIn(b"throw null", results[0])
        self.assertEqual(results[0], results[1])


if __name__ == "__main__":
    unittest.main()
