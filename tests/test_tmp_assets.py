import tempfile
import unittest
from collections import Counter
from pathlib import Path

from pipeline import tmp_assets

OLD = {"TextMeshProUGUI": "a" * 32, "TMP_FontAsset": "b" * 32, "TMP_Settings": "c" * 32}
NEW = {"TextMeshProUGUI": "1" * 32, "TMP_FontAsset": "2" * 32, "TMP_Settings": "3" * 32}
FONT_GUID = "f" * 32
HEAD = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"


def script(kind: str) -> str:
    return f"  m_Script: {{fileID: 11500000, guid: {OLD[kind]}, type: 3}}\n  m_Name:\n  m_EditorClassIdentifier:\n"


TEXT = ("--- !u!114 &1\nMonoBehaviour:\n" + script("TextMeshProUGUI")
        + f"  m_fontAsset: {{fileID: 11400000, guid: {FONT_GUID}, type: 2}}\n"
        "  m_textAlignment: 514\n  m_isAlignmentEnumConverted: 1\n  m_characterSpacing: 2\n  m_wordSpacing: 0\n"
        "  m_lineSpacing: -5\n  m_enableWordWrapping: 0\n  m_margin: {x: 0, y: 0, z: 0, w: 2}\n")
FONT = ("--- !u!114 &11400000\nMonoBehaviour:\n" + script("TMP_FontAsset")
        + "  m_fontInfo:\n    PointSize: 200\n    Scale: 1\n  m_glyphInfoList:\n"
        "  - id: 97\n    x: 1\n    width: 50\n    xAdvance: 100\n    scale: 1\n"
        "  - id: 65\n    x: 1\n    width: 50\n    xAdvance: 180\n    scale: 1\n"
        "  m_kerningInfo:\n    kerningPairs:\n    - AscII_Left: 70\n      AscII_Right: 114\n      XadvanceOffset: 3.5\n"
        "  m_kerningPair:\n    AscII_Left: 0\n    AscII_Right: 0\n    XadvanceOffset: 0\n"
        "  boldSpacing: 8\n  normalSpacingOffset: 0\n")
SETTINGS = "--- !u!114 &11400000\nMonoBehaviour:\n" + script("TMP_Settings") + "  m_enableKerning: 1\n"
OTHER = "--- !u!1 &5\nGameObject:\n  m_Name: m_lineSpacing\n  m_lineSpacing: 3\n"


def write(path: Path, text: str, guid: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text)
    path.with_name(path.name + ".meta").write_text(f"fileFormatVersion: 2\nguid: {guid}\n")


class TmpAssets(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        root = Path(self.tmp.name)
        self.export, self.package, self.assets = root / "export", root / "package", root / "project"
        for kind, guid in OLD.items():
            write(self.export / "Scripts" / "TextMeshPro-1.0" / "TMPro" / f"{kind}.cs", "", guid)
            write(self.package / "Runtime" / "TMP" / f"{kind}.cs", "", NEW[kind])
        write(self.assets / "Scene.unity", HEAD + OTHER + TEXT, "d" * 32)
        write(self.assets / "Font.asset", HEAD + FONT, FONT_GUID)
        write(self.assets / "TMP Settings.asset", HEAD + SETTINGS, "e" * 32)
        write(self.assets / "Plain.prefab", HEAD + OTHER, "9" * 32)

    def tearDown(self):
        self.tmp.cleanup()

    def run_step(self):
        return tmp_assets.run(self.assets, self.export, self.package)

    def test_conversion(self):
        stats = self.run_step()
        self.assertEqual(3, stats["files"])
        scene = (self.assets / "Scene.unity").read_text()
        for line in (f"guid: {NEW['TextMeshProUGUI']}, type: 3", "m_textAlignment: 65535", "m_HorizontalAlignment: 2",
                     "m_VerticalAlignment: 512", "m_characterSpacing: 1\n", "m_wordSpacing: 0\n",
                     "m_TextWrappingMode: 0", "m_margin: {x: 0, y: 0, z: 0, w: 2}"):
            self.assertIn(line, scene)
        self.assertIn("m_lineSpacing: -2.5\n", scene)
        self.assertIn(OTHER, scene)
        self.assertNotIn("m_isAlignmentEnumConverted", scene)
        font = (self.assets / "Font.asset").read_text()
        self.assertIn("boldSpacing: 4\n", font)  # 8 % of the lower case advance of 0.5 em
        self.assertIn("    - m_FirstGlyph: 70\n      m_FirstGlyphAdjustments: {xPlacement: 0, yPlacement: 0, xAdvance: 3.5,", font)
        self.assertIn("      m_SecondGlyph: 114\n", font)
        self.assertIn("  m_kerningPair:\n    AscII_Left: 0\n", font)
        self.assertIn("assetVersion: 2", (self.assets / "TMP Settings.asset").read_text())

    def test_idempotent_and_leaves_other_files(self):
        plain = self.assets / "Plain.prefab"
        before = plain.stat().st_mtime_ns
        self.run_step()
        first = {p: p.read_bytes() for p in self.assets.iterdir()}
        self.assertEqual(0, self.run_step()["files"])
        self.assertEqual(first, {p: p.read_bytes() for p in self.assets.iterdir()})
        self.assertEqual(before, plain.stat().st_mtime_ns)

    def test_subclass_of_the_game_keeps_its_script(self):
        stats = Counter()
        doc = TEXT.replace(OLD["TextMeshProUGUI"], "7" * 32)
        out = tmp_assets.convert(doc, {}, {}, {FONT_GUID: 0.5}, stats)
        self.assertIn("m_characterSpacing: 1\n", out)
        self.assertIn("7" * 32, out)


if __name__ == "__main__":
    unittest.main()
