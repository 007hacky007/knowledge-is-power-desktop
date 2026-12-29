"""Replace the game's texts about the PS4 phone app with the port's way of joining.

The texts live in UTF-16 TSV files (Media/StreamingAssets/Localisation/<lang>_text.loc). Edited
copies go into the shadPS4 mods overlay; the dump is never changed. Only the keys below are
replaced, and only for the languages listed; the replacement wording is the port's own.

Usage: python3 -m pipeline.texts <base folder> <patch folder> <mods folder>
"""
from __future__ import annotations

import sys
from pathlib import Path

LOC_DIR = Path("Media/StreamingAssets/Localisation")

_EN = {
    "ConnectDevice": "Scan the QR code with your phone to join",
    "Instructions_FigA": "Knowledge is Power is a multiplayer game that uses phones or tablets as controllers",
    "Instructions_FigB": "No app is needed. Every player scans the QR code in the top right corner of the "
                         "screen with their phone camera, and the controller opens in the browser",
    "Instructions_FigC": "Connect the phones to the same Wi-Fi network as this computer. "
                         "Press J to hide or show the QR code",
    "Instructions_FigD": "Tap PLAY on the phone to join the game, then follow the screen",
}

REPLACEMENTS: dict[str, dict[str, str]] = {
    "en": _EN,
    "en-US": _EN,
    "en-GB": _EN,
    "cs": {
        "ConnectDevice": "Naskenujte QR kód telefonem a připojte se",
        "Instructions_FigA": "Knowledge is Power je hra pro více hráčů, ve které jako ovladače "
                             "slouží telefony nebo tablety",
        "Instructions_FigB": "Žádná aplikace není potřeba. Každý hráč naskenuje fotoaparátem "
                             "telefonu QR kód v pravém horním rohu obrazovky a ovladač se otevře "
                             "v prohlížeči",
        "Instructions_FigC": "Připojte telefony ke stejné síti Wi-Fi jako tento počítač. "
                             "Klávesou J QR kód skryjete nebo zobrazíte",
        "Instructions_FigD": "Klepněte v telefonu na HRÁT, připojte se ke hře a pak sledujte obrazovku",
    },
}


class TextError(Exception):
    pass


def edit_loc(data: bytes, values: dict[str, str]) -> tuple[bytes, list[str]]:
    """Replace the text of the given keys; returns the new file and the keys found."""
    if not data.startswith(b"\xff\xfe"):
        raise TextError("localisation file is not UTF-16 LE with a byte order mark")
    text = data.decode("utf-16")
    lines = text.split("\r\n")
    found = []
    for i, line in enumerate(lines):
        key, sep, _old = line.partition("\t")
        if sep and key in values:
            new = values[key]
            if any(c in new for c in "\t\r\n"):
                raise TextError(f"replacement for {key} contains a tab or line break")
            lines[i] = f"{key}\t{new}"
            found.append(key)
    return "\r\n".join(lines).encode("utf-16"), found


def apply(base: Path, patch: Path, mods: Path) -> dict[str, list[str]]:
    done = {}
    for lang, values in REPLACEMENTS.items():
        rel = LOC_DIR / f"{lang}_text.loc"
        src = Path(patch) / rel
        if not src.is_file():
            src = Path(base) / rel
        if not src.is_file():
            continue
        data, found = edit_loc(src.read_bytes(), values)
        if found:
            out = Path(mods) / rel
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_bytes(data)
            done[lang] = found
    return done


def main(argv: list[str]) -> int:
    if len(argv) != 3:
        print(__doc__)
        return 2
    try:
        done = apply(Path(argv[0]), Path(argv[1]), Path(argv[2]))
    except (TextError, OSError) as e:
        print(f"texts: {e}", file=sys.stderr)
        return 1
    for lang, keys in done.items():
        print(lang, len(keys), "texts")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
