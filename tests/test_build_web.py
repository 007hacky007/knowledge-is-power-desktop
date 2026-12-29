import json
import struct
import tempfile
import unittest
import zlib
from pathlib import Path

from pipeline import build_web


def tiny_png(w=2, h=2) -> bytes:
    def chunk(kind, data):
        c = kind + data
        return struct.pack(">I", len(data)) + c + struct.pack(">I", zlib.crc32(c) & 0xFFFFFFFF)
    raw = b"".join(b"\x00" + bytes((9, 9, 9)) * w for _ in range(h))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


def prefab(*names):
    out = ["%YAML 1.1", "--- !u!114 &1", "MonoBehaviour:", "  mSprites:"]
    for i, n in enumerate(names):
        out += [f"  - name: {n}", f"    x: {i}", "    y: 1", "    width: 2", "    height: 2",
                "    borderLeft: 1", "    borderRight: 2", "    borderTop: 3", "    borderBottom: 4",
                "    paddingLeft: 0", "    paddingRight: 0", "    paddingTop: 0", "    paddingBottom: 0"]
    out.append("  mPixelSize: 1")
    return "\n".join(out) + "\n"


SOUNDS = """{ "sounds": [
  { "soundEvent": "GENERIC_BUTTON_CLICKED", "type": "ONE_SHOT", "soundPath": "ui_click_general", },
  { "soundEvent": "NESTED", "type": "ONE_SHOT", "soundPath": "Question_Phase/ui_pick", },
  { "soundEvent": "VARIANTS", "type": "ONE_SHOT", "soundPath": "ui_menu_unfold", },
  { "soundEvent": "LOOPY", "type": "LOOPING", "soundPath": "ui_click_general", },
  { "soundEvent": "TEST_0", "type": "ONE_SHOT", "soundPath": "ui_click_general", },
  { "soundEvent": "GONE", "type": "ONE_SHOT", "soundPath": "nothing_here", },
] }"""


def make_web(root: Path) -> Path:
    web = root / "web"
    (web / "js").mkdir(parents=True)
    (web / "test").mkdir()
    (web / "index.html").write_text("<!doctype html><title>x</title>\n")
    (web / "sw.js").write_text("// sw\n")
    (web / "js" / "main.js").write_text("export {};\n")
    (web / "README.md").write_text("doc\n")
    (web / "test" / "a.test.mjs").write_text("x\n")
    return web


def make_export(root: Path) -> Path:
    a = root / "Assets"
    t = a / "Texture2D"
    t.mkdir(parents=True)
    (a / "GameObject").mkdir()
    for name, sprites in (("GUISharedNewAtlas", ("icon_tv", "squareNoPadding")),
                          ("GUIKipARGB", ("answer_button_off",)), ("GUIAdditive", ("additive_glow",))):
        (t / f"{name}.png").write_bytes(tiny_png(4, 4))
        (a / "GameObject" / f"{name}.prefab").write_text(prefab(*sprites))
    (t / "sunburstBand.png").write_bytes(tiny_png())
    r = a / "Resources"
    av = r / "controlledimages" / "avatars"
    av.mkdir(parents=True)
    for f in ("avatarNoOutline_Princess", "avatarWithOutline_Princess", "winnerAvatar_Cowgirl"):
        (av / f"{f}.png").write_bytes(tiny_png())
    doors = r / "controlledimages" / "doors"
    doors.mkdir()
    for f in ("door_01", "door_glitter_01", "door_03"):
        (doors / f"{f}.png").write_bytes(tiny_png())
    (r / "localisedlogoimages").mkdir()
    (r / "localisedlogoimages" / "mainLogo_EN.png").write_bytes(tiny_png())
    (a / "Font").mkdir()
    (a / "Font" / "Museo Cyrl 700.otf").write_bytes(b"OTTO-museo")
    (a / "Font" / "FedraSansArabicAR+LT-Medium.otf").write_bytes(b"OTTO-arabic")
    (a / "Font" / "Other.ttf").write_bytes(b"x")
    loc = r / "localisation"
    loc.mkdir()
    (loc / "appText_en.loc.loc").write_bytes(
        "String Id\tLocalised Text\r\nHello\tHi there\r\nTabbed\ta\tb\r\nNoTab\r\n".encode("utf-8"))
    (loc / "appText_cs.loc.loc").write_bytes("﻿String Id\tLocalised Text\r\nHello\tAhoj\r\n".encode("utf-8"))
    (loc / "appText_DBG_KEYS.loc.loc").write_bytes(b"String Id\tLocalised Text\r\nHello\tHello\r\n")
    s = r / "audio" / "sounds"
    (s / "question_phase").mkdir(parents=True)
    (s / "ui_menu_unfold").mkdir()
    (r / "audio" / "SoundData.json").write_text(SOUNDS)
    (s / "ui_click_general.ogg").write_bytes(b"OggS1")
    (s / "question_phase" / "ui_pick.ogg").write_bytes(b"OggS2")
    (s / "ui_menu_unfold" / "ui_menu_unfold_02.ogg").write_bytes(b"OggS3")
    (s / "ui_menu_unfold" / "ui_menu_unfold_01.ogg").write_bytes(b"OggS4")
    return a


class BuildWebTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        self.web = make_web(self.root)
        self.assets = make_export(self.root)
        self.out = self.root / "work" / "web-dist"
        self.warnings = []

    def tearDown(self):
        self.tmp.cleanup()

    def build(self, **kw):
        kw.setdefault("assets", self.assets)
        return build_web.build(self.web, out=self.out, warn=self.warnings.append, **kw)

    def manifest(self):
        return json.loads((self.out / "art" / "manifest.json").read_text())

    def test_copies_web_without_tests_and_md(self):
        res = self.build()
        self.assertEqual(res["mode"], "art")
        self.assertTrue((self.out / "js" / "main.js").is_file())
        self.assertFalse((self.out / "test").exists())
        self.assertFalse((self.out / "README.md").exists())
        self.assertFalse(Path(str(self.out) + ".tmp").exists())
        pre = json.loads((self.out / "precache.json").read_text())
        self.assertIn("art/manifest.json", pre["files"])
        self.assertNotIn("sw.js", pre["files"])

    def test_atlases(self):
        self.build()
        m = self.manifest()
        self.assertEqual(m["atlas"]["image"], "art/gui/shared.png")
        self.assertNotIn("mode", m["atlas"])
        self.assertEqual(m["atlas"]["sprites"]["icon_tv"],
                         {"x": 0, "y": 1, "w": 2, "h": 2, "border": [1, 2, 3, 4], "padding": [0, 0, 0, 0]})
        self.assertEqual(m["atlases"]["argb"]["mode"], "colour")
        self.assertEqual(m["atlases"]["additive"]["mode"], "mask")
        self.assertNotIn("versatile", m["atlases"])
        self.assertTrue(any("GUIKipVersatile" in w for w in self.warnings))
        self.assertTrue((self.out / "art" / "gui" / "argb.png").is_file())

    def test_avatars_doors_ui(self):
        self.build()
        m = self.manifest()
        self.assertEqual(m["avatars"]["GOFF"], {"plain": "art/avatars/avatarNoOutline_Princess.png",
                                                "outline": "art/avatars/avatarWithOutline_Princess.png"})
        self.assertEqual(m["avatars"]["COWGIRL"], {"winner": "art/avatars/winnerAvatar_Cowgirl.png"})
        self.assertNotIn("SCIENTIST", m["avatars"])
        self.assertEqual(m["doors"][0], {"door": "art/doors/door_01.png", "glitter": "art/doors/door_glitter_01.png"})
        self.assertEqual(m["doors"][1], {})
        self.assertEqual(m["doors"][2], {"door": "art/doors/door_03.png"})
        self.assertEqual(m["ui"], {"sunburst": "art/ui/sunburstBand.png"})
        self.assertEqual(m["logos"], {"EN": "art/logos/mainLogo_EN.png"})

    def test_fonts_roles(self):
        self.build()
        f = self.manifest()["fonts"]
        self.assertEqual(f["heading"], "art/fonts/Museo Cyrl 700.otf")
        self.assertEqual(f["body"], f["heading"])
        self.assertEqual(f["arabic"], "art/fonts/FedraSansArabicAR+LT-Medium.otf")
        self.assertNotIn("Other.ttf", " ".join(f.values()))

    def test_sounds(self):
        self.build()
        s = self.manifest()["sounds"]
        self.assertEqual(s["GENERIC_BUTTON_CLICKED"], "art/sounds/ui_click_general.ogg")
        self.assertEqual(s["NESTED"], "art/sounds/ui_pick.ogg", "folder names match case-insensitively")
        self.assertEqual(s["VARIANTS"], "art/sounds/ui_menu_unfold_01.ogg", "first variant of a folder")
        for skipped in ("LOOPY", "TEST_0", "GONE"):
            self.assertNotIn(skipped, s)
        self.assertTrue(any("nothing_here" in w for w in self.warnings))
        self.assertEqual((self.out / "art" / "sounds" / "ui_click_general.ogg").read_bytes(), b"OggS1")

    def test_no_sounds_flag(self):
        self.build(sounds=False)
        self.assertNotIn("sounds", self.manifest())
        self.assertFalse((self.out / "art" / "sounds").exists())

    def test_i18n(self):
        self.build()
        idx = json.loads((self.out / "i18n" / "index.json").read_text())
        self.assertEqual(idx, {"default": "en", "languages": {"cs": "i18n/cs.json", "en": "i18n/en.json"}})
        self.assertEqual(json.loads((self.out / "i18n" / "en.json").read_text()), {"Hello": "Hi there", "Tabbed": "a\tb"})
        self.assertEqual(json.loads((self.out / "i18n" / "cs.json").read_text()), {"Hello": "Ahoj"})

    def test_neutral_without_export_or_with_no_art(self):
        for kw in ({"assets": self.root / "missing"}, {"art": False}):
            res = self.build(**kw)
            self.assertEqual(res["mode"], "neutral")
            self.assertFalse((self.out / "art").exists())
            self.assertFalse((self.out / "i18n").exists())
            self.assertTrue((self.out / "index.html").is_file())

    def test_rebuild_replaces_output(self):
        self.build()
        (self.out / "stale.txt").write_text("x")
        self.build()
        self.assertFalse((self.out / "stale.txt").exists())

    def test_missing_page_source(self):
        with self.assertRaises(build_web.BuildError):
            build_web.build(self.root / "nope", self.out, self.assets)

    def test_lenient_json_and_loc(self):
        self.assertEqual(build_web.lenient_json('{"a": [1, 2,], // c\n "b": "x,}",}'), {"a": [1, 2], "b": "x,}"})
        self.assertEqual(build_web.parse_loc(b"H\tH\nA\tb\nbad\nC\tc d\te\n"), {"A": "b", "C": "c d\te"})


if __name__ == "__main__":
    unittest.main()
