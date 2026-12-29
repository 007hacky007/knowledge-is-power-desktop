"""Switch post-processing effects off in the game's PostProcessingProfile assets.

Writes edited copies of the asset files that hold the profiles into the shadPS4 mods
overlay. Used to find which effect the emulator renders wrongly, and as a workaround.
Needs UnityPy and the Il2CppDumper DummyDll folder (for the field layout).

Usage: python3 -m pipeline.postfx <merged Media folder> <mods folder> <dummydll> effect [effect ...]
  effects: bloom screenSpaceReflection ambientOcclusion depthOfField motionBlur antialiasing
           colorGrading chromaticAberration grain vignette
"""
from __future__ import annotations

import sys
from pathlib import Path

PROFILE_FILES = ("sharedassets2.assets", "sharedassets12.assets", "sharedassets22.assets")
PROFILE_CLASS = "UnityEngine.PostProcessing.PostProcessingProfile"


def apply(media: Path, mods: Path, dummydll: Path, effects: list[str]) -> list[str]:
    import UnityPy
    from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator

    gen = TypeTreeGenerator("5.6.3f1")
    gen.load_local_dll_folder(str(dummydll))
    nodes = gen.get_nodes_up("Assembly-CSharp", PROFILE_CLASS)
    changed = []
    for name in PROFILE_FILES:
        env = UnityPy.load(str(media / "globalgamemanagers.assets"), str(media / name))
        target = next(f for f in env.files.values() if getattr(f, "name", "") == name)
        dirty = False
        for obj in env.objects:
            if obj.type.name != "MonoBehaviour" or obj.assets_file.name != name:
                continue
            try:
                script = obj.read(check_read=False).m_Script.read()
            except Exception:
                continue
            if script.m_ClassName != "PostProcessingProfile":
                continue
            tree = obj.read_typetree(nodes, check_read=False)
            for effect in effects:
                if effect in tree and tree[effect].get("m_Enabled"):
                    tree[effect]["m_Enabled"] = False
                    changed.append(f"{tree.get('m_Name')}.{effect}")
                    dirty = True
            obj.save_typetree(tree, nodes)
        if dirty:
            out = Path(mods) / "Media" / name
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_bytes(target.save())
    return changed


def main(argv: list[str]) -> int:
    if len(argv) < 4:
        print(__doc__)
        return 2
    changed = apply(Path(argv[0]), Path(argv[1]), Path(argv[2]), argv[3:])
    print(f"{len(changed)} effects switched off")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
