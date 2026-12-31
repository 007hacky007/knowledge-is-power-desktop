"""Move the exported TextMesh Pro data to the TextMesh Pro that ships inside Unity (com.unity.ugui).

The game was made with TextMesh Pro 1.0.55; the project uses the editor's own package, so nothing of TextMesh Pro
is distributed. This step edits the exported YAML of the player's copy:

  - script GUIDs of the exported TMP components and assets -> the package's GUIDs
  - text components: alignment -> horizontal + vertical alignment, word wrapping flag -> wrapping mode, and the
    spacing values from font units of the sampled font to 1/100 em
  - font assets: bold spacing to the new unit, legacy kerning pairs to the legacy layout the package upgrades from
  - TMP_Settings: assetVersion, so the editor does not ask to import the essential resources

The font and sprite assets themselves (glyph and character tables) are upgraded by the package's own code, run by
pipeline/unity_editor/KipTmpUpgrade.cs after the import. Everything else (margins, font style, auto size limits,
extra padding, material references) has the same field names in the package.

Idempotent: every conversion keys on something it removes (old GUID, m_isAlignmentEnumConverted). Files without
TextMesh Pro data are not written.

CLI: python3 -m pipeline.tmp_assets [--project work/project]
"""
from __future__ import annotations

import os
import re
from collections import Counter
from pathlib import Path

from pipeline import config

GUID_LINE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
TEXT_EXT = (".unity", ".prefab", ".asset")
OLD_MARK = "m_isAlignmentEnumConverted"  # written by the 1.0.55 text components only
SPACING = ("m_characterSpacing", "m_wordSpacing", "m_lineSpacing", "m_lineSpacingMax", "m_paragraphSpacing")
ASSET_VERSION = "2"  # TMP_Settings.s_CurrentAssetVersion of the package
KERNING = re.compile(r"^( *)- AscII_Left: (\d+)\n +AscII_Right: (\d+)\n +XadvanceOffset: (\S+)$", re.M)


def script_guids(root: Path) -> dict[str, str]:
    """Type name -> script GUID for every .cs.meta below root."""
    out = {}
    for dirpath, _dirs, files in os.walk(root):
        for f in files:
            if f.endswith(".cs.meta"):
                m = GUID_LINE.search((Path(dirpath) / f).read_text(errors="replace"))
                if m:
                    out[f[:-len(".cs.meta")]] = m.group(1)
    return out


def guid_map(export_assets: Path, package: Path) -> tuple[dict[str, str], dict[str, str]]:
    """(exported stub GUID -> package GUID, exported stub GUID -> type name)."""
    old: dict[str, str] = {}
    for d in sorted((Path(export_assets) / "Scripts").glob("TextMeshPro*")):
        old.update(script_guids(d))
    new = script_guids(Path(package) / "Runtime" / "TMP")
    if not old or not new:
        raise FileNotFoundError(f"TextMesh Pro script metas not found ({len(old)} exported, {len(new)} in the package)")
    both = sorted(set(old) & set(new))
    return {old[t]: new[t] for t in both}, {old[t]: t for t in both}


def _field(doc: str, name: str) -> str | None:
    m = re.search(rf"^ +{name}: *(.*)$", doc, re.M)
    return m.group(1).strip() if m else None


def _set(doc: str, name: str, value: str) -> str:
    return re.sub(rf"^(  {name}:) .*$", lambda m: f"{m.group(1)} {value}", doc, count=1, flags=re.M)


def _num(v: float) -> str:
    return f"{round(v, 5):g}"


def font_units(assets: Path) -> dict[str, float]:
    """Font asset GUID -> factor from the old spacing unit (font units) to the new one (1/100 of the font size)."""
    out = {}
    for p in Path(assets).rglob("*.asset"):
        meta = p.with_name(p.name + ".meta")
        if not meta.is_file():
            continue
        with open(p, "rb") as fh:
            head = fh.read(4096)
        if b"m_fontInfo:" not in head:
            continue
        text = p.read_text(errors="replace")
        info = text[text.index("m_fontInfo:"):]
        size, scale = _field(info, "PointSize"), _field(info, "Scale")
        guid = GUID_LINE.search(meta.read_text(errors="replace"))
        if guid and size and float(size):
            out[guid.group(1)] = 100.0 * float(scale or 1) / float(size)
    return out


def convert_text(doc: str, units: dict[str, float], stats: Counter) -> str:
    """A TextMeshPro / TextMeshProUGUI component (or a subclass of the game) in the 1.0.55 layout."""
    ref = re.search(r"^  m_fontAsset: \{fileID: -?\d+, guid: ([0-9a-f]{32})", doc, re.M)
    k = units.get(ref.group(1)) if ref else None
    for name in SPACING:
        v = _field(doc, name)
        if v is None or float(v) == 0:
            continue
        if k is None:
            stats["spacing_without_font"] += 1
            continue
        doc = _set(doc, name, _num(float(v) * k))
        stats["spacings"] += 1
    align = _field(doc, "m_textAlignment")
    if align is not None and int(align) != 0xFFFF:
        a = int(align)
        doc = _set(doc, "m_textAlignment", f"65535\n  m_HorizontalAlignment: {a & 0xFF}\n  m_VerticalAlignment: {a & 0xFF00}")
    doc = re.sub(r"^  m_enableWordWrapping:", "  m_TextWrappingMode:", doc, flags=re.M)  # 0 NoWrap, 1 Normal
    doc = re.sub(rf"^  {OLD_MARK}: .*\n", "", doc, flags=re.M)
    stats["texts"] += 1
    return doc


def convert_font(doc: str, stats: Counter) -> str:
    """A 1.0.55 font asset. 1.0.55 widens bold text by boldSpacing percent of each glyph's advance; the package adds
    boldSpacing/100 em, so scale it by the average lower case advance in em."""
    size = _field(doc, "PointSize")
    advances = [float(a) for i, a in re.findall(r"^  - id: (\d+)\n(?: +(?!xAdvance)\w+: .*\n)+ +xAdvance: (\S+)", doc, re.M)
                if 97 <= int(i) <= 122]
    if size and float(size):
        if advances and (bold := _field(doc, "boldSpacing")) is not None:
            doc = _set(doc, "boldSpacing", _num(float(bold) * sum(advances) / len(advances) / float(size)))
        scale = _field(doc[doc.index("m_fontInfo:"):], "Scale") if "m_fontInfo:" in doc else None
        if (offset := _field(doc, "normalSpacingOffset")) is not None and float(offset):
            doc = _set(doc, "normalSpacingOffset", _num(float(offset) * 100 * float(scale or 1) / float(size)))

    def pair(m):
        i = m.group(1) + "  "
        zero = "{xPlacement: 0, yPlacement: 0, xAdvance: 0, yAdvance: 0}"
        first = "{xPlacement: 0, yPlacement: 0, xAdvance: %s, yAdvance: 0}" % m.group(4)
        stats["kerning_pairs"] += 1
        return (f"{m.group(1)}- m_FirstGlyph: {m.group(2)}\n{i}m_FirstGlyphAdjustments: {first}\n"
                f"{i}m_SecondGlyph: {m.group(3)}\n{i}m_SecondGlyphAdjustments: {zero}")

    stats["fonts"] += 1
    return KERNING.sub(pair, doc)


def convert(text: str, guids: dict[str, str], types: dict[str, str], units: dict[str, float], stats: Counter) -> str:
    """One YAML file."""
    parts = re.split(r"(?m)^(?=--- )", text)
    for i, doc in enumerate(parts):
        script = re.search(r"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32})", doc)
        kind = types.get(script.group(1)) if script else None
        if re.search(rf"^  {OLD_MARK}:", doc, re.M):
            doc = convert_text(doc, units, stats)
        if kind == "TMP_FontAsset":
            doc = convert_font(doc, stats)
        elif kind == "TMP_Settings" and _field(doc, "assetVersion") is None:
            doc = re.sub(r"^(  m_EditorClassIdentifier:.*\n)", rf"\g<1>  assetVersion: {ASSET_VERSION}\n", doc,
                         count=1, flags=re.M)
        parts[i] = doc
    out = "".join(parts)
    for old, new in guids.items():
        ref = f"guid: {old}, type: 3"
        stats["script_refs"] += out.count(ref)
        out = out.replace(ref, f"guid: {new}, type: 3")
    return out


def run(assets: Path, export_assets: Path, package: Path) -> dict:
    guids, types = guid_map(export_assets, package)
    units = font_units(assets)
    stats: Counter = Counter(files=0)
    for dirpath, _dirs, files in os.walk(assets):
        if "StreamingAssets" in Path(dirpath).parts:
            continue
        for f in files:
            if not f.endswith(TEXT_EXT):
                continue
            p = Path(dirpath) / f
            data = p.read_bytes()
            if not data.startswith(b"%YAML"):
                continue
            if OLD_MARK.encode() not in data and not any(g.encode() in data for g in guids):
                continue
            text = data.decode("utf-8").replace("\r\n", "\n")  # Windows line ends
            new = convert(text, guids, types, units, stats)
            if new != text:
                p.write_bytes(new.encode("utf-8"))
                stats["files"] += 1
    return dict(stats)


def needs_upgrade(assets: Path, package: Path) -> bool:
    """A font or sprite asset that the package has not upgraded and saved yet."""
    new = script_guids(Path(package) / "Runtime" / "TMP")
    wanted = [new[t] for t in ("TMP_FontAsset", "TMP_SpriteAsset") if t in new]
    for p in Path(assets).rglob("*.asset"):
        data = p.read_bytes()
        if any(g.encode() in data[:2000] for g in wanted) and b"m_Version: 1.1.0" not in data:
            return True
    return False


def package_dir(unity_app: Path) -> Path:
    return config.unity_resources(unity_app) / "PackageManager" / "BuiltInPackages" / "com.unity.ugui"


def main(argv=None) -> int:
    import argparse
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--project", type=Path)
    a = ap.parse_args(argv)
    c = config.load()
    project = a.project or c.work_dir / "project"
    print(run(project / "Assets", c.work_dir / "export" / "game" / "ExportedProject" / "Assets", package_dir(c.unity_app)))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
