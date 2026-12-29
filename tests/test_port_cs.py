"""Builds and runs the C# tests of the port's image helpers and JSON writer outside Unity (the SDK's compiler, no project build)."""
import json
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
SRC = REPO / "native/rebuild/own/Assembly-CSharp"
SOURCES = [SRC / "Wish.Core/NativeImageUtil.cs", SRC / "Port/PS4/PortMainThread.cs",
           REPO / "tests/cs_port/UnityStubs.cs", REPO / "tests/cs_port/PortTests.cs"]


def toolchain():
    """(csc.dll, runtime version, reference assemblies) of the newest installed .NET, or None."""
    if not shutil.which("dotnet"):
        return None
    out = subprocess.run(["dotnet", "--list-runtimes"], capture_output=True, text=True).stdout
    runtimes = re.findall(r"^Microsoft\.NETCore\.App (\S+) \[(.+)\]$", out, re.M)
    if not runtimes:
        return None
    version, shared = runtimes[-1]
    csc = sorted(Path(shared).parents[1].glob("sdk/*/Roslyn/bincore/csc.dll"))
    refs = [p for p in (Path(shared) / version).glob("*.dll") if p.name.startswith(("System.", "mscorlib", "netstandard"))
            and ".Native" not in p.name]
    return (csc[-1], version, refs) if csc else None


JSON_SOURCES = [SRC / "MiniJSON/Json.cs", REPO / "tests/cs_port/JsonTests.cs"]


class PortCsTest(unittest.TestCase):
    def build_and_run(self, sources):
        tc = toolchain()
        if tc is None:
            self.skipTest("no .NET SDK")
        csc, version, refs = tc
        with tempfile.TemporaryDirectory() as d:
            exe = Path(d) / "PortTests.dll"
            r = subprocess.run(["dotnet", str(csc), "-nologo", "-target:exe", "-nostdlib", f"-out:{exe}",
                                *[f"-r:{p}" for p in refs], *map(str, sources)], capture_output=True, text=True, timeout=60)
            self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
            exe.with_suffix(".runtimeconfig.json").write_text(json.dumps(
                {"runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": version}}}))
            r = subprocess.run(["dotnet", str(exe)], capture_output=True, text=True, timeout=60)
        self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
        return r.stdout

    def test_port_image_helpers(self):
        self.assertIn("ok   work runs on the main thread", self.build_and_run(SOURCES))

    def test_json_writer(self):
        self.build_and_run(JSON_SOURCES)

if __name__ == "__main__":
    unittest.main()
