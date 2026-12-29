"""Build the Unity 6 project of the native rebuild: work/project.

merge -> placeholder classes from the game's binary -> AssetRipper export -> skeleton scripts -> project (export clone, packages, our scripts bound to the
exported MonoScript GUIDs) -> Unity import -> texture import fix -> Unity re-import -> TextMeshPro asset upgrade -> verify (open every
scene and prefab, count missing scripts) -> report.

Usage: python3 -m pipeline.build_project [--no-unity] [--sync-only] [--audio]
  --sync-only   only re-sync Assets/Scripts from skeleton + native/rebuild/src (no Unity run); use while translating
  --no-unity    build the project folder but do not start the editor
  --audio       also convert the Wwise audio (pipeline.audio: banks -> PortAudio JSON + Ogg Vorbis, incl. the Czech dub
                from the 1.01 patch) and install it into the project (StreamingAssets/PortAudio). Without it the
                project has no StreamingAssets/Audio and the game runs silent
Reports: work/reports/{unity-import,unity-reimport,unity-verify}.log, compile.md, project.md, project.json.
"""
from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys
import time
from pathlib import Path

from pipeline import compile_report, config, dump_code, extract_game, fix_textures, glyphs, guid_align, inputs, merge, scripts, shaders, tmp_assets, unity

STATE = ".project-state.json"
EDITOR_SRC = Path(__file__).with_name("unity_editor")
# Plugins/Assembly-CSharp-firstpass and Scripts are the stubs; ours come from scripts.sync
SKIP_ASSETS = {"Scripts", "Scripts.meta", "Plugins", "Plugins.meta"}
# What Unity 6 needs besides the module list AssetRipper writes (both are built into the editor install)
EXTRA_PACKAGES = {"com.unity.ugui": "2.6.0", "com.unity.timeline": "6.6.0"}


def cow_copy(src: Path, dst: Path) -> None:
    """Copy a file or folder; copy-on-write clones on APFS (no extra disk), plain copy elsewhere."""
    dst.parent.mkdir(parents=True, exist_ok=True)
    if sys.platform == "darwin":
        if subprocess.run(["/bin/cp", "-c", "-R", "-p", str(src), str(dst)], capture_output=True).returncode == 0:
            return
        if dst.exists():
            shutil.rmtree(dst) if dst.is_dir() else dst.unlink()
    shutil.copytree(src, dst) if src.is_dir() else shutil.copy2(src, dst)


def clone_export(export: Path, dst: Path, audio: bool) -> None:
    for e in sorted(export.iterdir()):
        if e.name != "Assets":
            cow_copy(e, dst / e.name)
            continue
        for a in sorted(e.iterdir()):
            if a.name in SKIP_ASSETS:
                continue
            if a.name == "StreamingAssets" and not audio:
                for s in sorted(a.iterdir()):
                    if s.name not in ("Audio", "Audio.meta"):
                        cow_copy(s, dst / "Assets" / "StreamingAssets" / s.name)
                continue
            cow_copy(a, dst / "Assets" / a.name)


def write_manifest(project: Path) -> None:
    path = project / "Packages" / "manifest.json"
    data = json.loads(path.read_text()) if path.is_file() else {"dependencies": {}}
    deps = {k: v for k, v in data["dependencies"].items() if k.startswith("com.unity.modules.")}
    deps.update(EXTRA_PACKAGES)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({"dependencies": dict(sorted(deps.items()))}, indent=2) + "\n")


def remove_embedded_ugui(project: Path) -> None:
    """Older projects embedded a patched copy of the ugui package to hide its TextMeshPro; the editor's own is used now."""
    dst = project / "Packages" / "com.unity.ugui"
    if dst.is_dir():
        shutil.rmtree(dst)


def fix_quality(project: Path, log=print) -> None:
    """The export's m_PerPlatformDefaultQuality names level 5 for Standalone, but only 2 levels exist (0 PS4, 1 MobileClient).
    Runtime log (PortObserver [KipQuality]) shows Unity picks level 0 anyway; pin Standalone/PS4 defaults to the top
    level so it does not depend on clamping. Idempotent."""
    import re
    path = project / "ProjectSettings" / "QualitySettings.asset"
    if not path.is_file():
        return
    text = path.read_text()
    new = re.sub(r"^(    (?:Standalone|PS4|OSX|Windows|Linux): )\d+$", r"\g<1>0", text, flags=re.M)
    if new != text:
        path.write_text(new)
    log("quality: Standalone default level 0" + (" (changed)" if new != text else ""))


def install_editor_scripts(project: Path) -> None:
    dst = project / "Assets" / "Editor" / "KipPipeline"
    dst.mkdir(parents=True, exist_ok=True)
    for p in EDITOR_SRC.glob("*.cs"):
        shutil.copyfile(p, dst / p.name)


def install_key_glyphs(c: config.Config, project: Path, log=print) -> None:
    """Keyboard key prompts as Unity assets (Assets/Port/Resources/KipKeyGlyphs), swapped in by PortKeyHints."""
    fonts = [c.work_dir / "export" / f for f in ("app/ExportedProject/Assets/Font/CaeciliaET-Bold.ttf",  # with the phone app
                                                 "game/ExportedProject/Assets/Font/Museo Cyrl 700.otf")]
    font = next((f for f in fonts if f.is_file()), None)
    if font is None:
        log(f"key glyphs: no font found ({fonts[-1]}); skipped")
        return
    log("key glyphs:", ", ".join(glyphs.unity_keycaps(project, str(font))))


def sync_scripts(c: config.Config, project: Path, export: Path) -> dict:
    lay = scripts.collect(c)
    metas = guid_align.bind_table(export / "Assets", list(lay.script_rels()))
    stats = scripts.sync(lay, project, metas)
    stats["translated"] = len(lay.translated)
    stats["bound_by_stub_meta"] = len(metas)
    return stats


def prepare_project(c: config.Config, export: Path, project: Path, audio: bool, log=print) -> bool:
    """(Re)create the project from the export when the export changed; then sync scripts. True when rebuilt."""
    marker = (export.parent / ".export-complete").read_text()
    state_path = project / STATE
    want = {"export": marker, "audio": audio}
    rebuilt = False
    if not (state_path.is_file() and json.loads(state_path.read_text()) == want):
        tmp = project.with_name(project.name + ".tmp")
        if tmp.exists():
            shutil.rmtree(tmp)
        clone_export(export, tmp, audio)
        write_manifest(tmp)
        if (project / "Library").is_dir():  # keep Unity's import cache
            (project / "Library").rename(tmp / "Library")
        if project.exists():
            shutil.rmtree(project)
        tmp.rename(project)
        state_path.write_text(json.dumps(want))
        rebuilt = True
    remove_embedded_ugui(project)
    fix_quality(project, log)
    install_editor_scripts(project)
    install_key_glyphs(c, project, log)
    shaders.install(c, project, log)
    log("textmeshpro:", tmp_assets.run(project / "Assets", export / "Assets", tmp_assets.package_dir(c.unity_app)))
    from pipeline import fix_anims  # Unity 6 ignores m_EulerCurves of exported clips; idempotent
    log("anims:", fix_anims.run(project / "Assets"))
    from pipeline import fix_cubemaps  # BC6H HDR cubemaps with prefiltered mips instead of LDR PNG strips; idempotent
    r = fix_cubemaps.run(c.work_dir / "merged" / "Media", project)
    log("cubemaps:", len(r["converted"]), "converted", r["skipped"])
    log("scripts:", sync_scripts(c, project, export))
    # the phone transport plugin (native/kipnet -> Assets/PortNative/kipnet), rebuilt when the Go sources change
    from pipeline import build_native
    build_native.ensure_installed(project, c.work_dir / "native", log=log)
    return rebuilt


def import_project(c: config.Config, project: Path, reports: Path, log=print) -> int:
    """Import in Unity, then restore the texture import settings the export loses; re-import when any changed."""
    reports.mkdir(parents=True, exist_ok=True)
    editor = c.unity_editor
    rc = unity.run_batch(editor, project, ["-accept-apiupdate"], reports / "unity-import.log")
    log(f"unity import exit {rc}")
    if rc != 0 and not (reports / "unity-import.log").is_file():
        return rc
    report = fix_textures.run(c.work_dir / "merged" / "Media", project)
    (reports / "fix-textures.json").write_text(json.dumps(report, indent=1))
    log(f"fix_textures: {report['changed']} texture metas changed")
    if report["changed"]:
        rc = unity.run_batch(editor, project, [], reports / "unity-reimport.log")
        log(f"unity re-import exit {rc}")
    if rc == 0 and tmp_assets.needs_upgrade(project / "Assets", tmp_assets.package_dir(c.unity_app)):
        rc = unity.run_batch(editor, project, ["-executeMethod", "KipTmpUpgrade.Run"], reports / "unity-tmp-upgrade.log")
        log(f"unity textmeshpro asset upgrade exit {rc}")
    return rc


def verify(c: config.Config, project: Path, reports: Path) -> dict | None:
    out = reports / "verify.json"
    if out.exists():
        out.unlink()
    unity.run_batch(c.unity_editor, project, ["-executeMethod", "KipVerify.Run", "-kipVerifyOut", str(out)],
                    reports / "unity-verify.log")
    return json.loads(out.read_text()) if out.is_file() else None


def shader_stats(project: Path) -> dict:
    shaders = list((project / "Assets" / "Shader").rglob("*.shader"))
    dummy = [s for s in shaders if b"//DummyShaderTextExporter" in s.read_bytes()]
    return {"shaders": len(shaders), "placeholders": len(dummy)}


def project_report(c: config.Config, export: Path, project: Path, lay: scripts.Layout, verified: dict | None,
                   compile_rep, timings: dict) -> dict:
    assets = project / "Assets"
    stubs = guid_align.stub_scripts(export / "Assets")
    bound_keys = {guid_align.skeleton_key(r) for r in lay.script_rels()}
    bound_keys |= {k for k in stubs if k.startswith("TextMeshPro")}  # pipeline.tmp_assets moves these to the package
    counts = guid_align.component_counts(export / "Assets", stubs)
    by_asm: dict[str, dict[str, int]] = {}
    unbound: dict[str, int] = {}
    for kind, cnt in counts["by_kind"].items():
        for key, n in cnt.items():
            asm = key.split("|")[0]
            d = by_asm.setdefault(asm, {"scene": 0, "prefab": 0, "asset": 0, "unbound": 0})
            d[kind] += n
            if key not in bound_keys:
                d["unbound"] += n
                unbound[key] = unbound.get(key, 0) + n
    unity_refs = sum(n for (fid, _g), n in counts["unmatched_refs"].items() if fid != "11500000")
    unresolved = sum(n for (fid, _g), n in counts["unmatched_refs"].items() if fid == "11500000")
    third = set(scripts.third_party(c))
    rep = {
        "scenes": len(list(assets.rglob("*.unity"))),
        "prefabs": len(list(assets.rglob("*.prefab"))),
        "scripts": {"files": sum(1 for _ in lay.script_rels()),
                    "translated": len(lay.translated), "stub_scripts_in_export": len(stubs)},
        "components_by_assembly": dict(sorted(by_asm.items())),
        "third_party_components": {a: sum(v[k] for k in ("scene", "prefab", "asset")) for a, v in sorted(by_asm.items())
                                   if a in third},
        "components_unbound_static": sum(unbound.values()) + unresolved,
        "components_script_unresolved_by_assetripper": unresolved,
        "unbound_types": dict(sorted(unbound.items(), key=lambda kv: -kv[1])[:30]),
        "unity_builtin_script_refs": unity_refs,
        "shaders": shader_stats(project),
        "compile_errors": compile_rep.total if compile_rep else None,
        "timings_s": timings,
    }
    if verified:
        miss = sum(s["missing"] for s in verified["scenes"]) + sum(p["missing"] for p in verified["prefabs"])
        comps = sum(s["components"] for s in verified["scenes"]) + sum(p["components"] for p in verified["prefabs"])
        asm: dict[str, int] = {}
        for s in verified["scenes"] + verified["prefabs"]:
            for k, v in s["by_assembly"].items():
                asm[k] = asm.get(k, 0) + v
        rep["unity_verify"] = {"components": comps, "missing_script": miss, "monobehaviours_by_assembly": dict(sorted(asm.items()))}
    return rep


def write_report(rep: dict, out: Path) -> None:
    out.mkdir(parents=True, exist_ok=True)
    (out / "project.json").write_text(json.dumps(rep, indent=1))
    lines = ["# Project report", "", f"- scenes: {rep['scenes']}, prefabs: {rep['prefabs']}",
             f"- scripts in project: {rep['scripts']['files']} ({rep['scripts']['translated']} translated)",
             f"- shaders: {rep['shaders']['shaders']}, placeholders (PS4 binary, not decompilable): {rep['shaders']['placeholders']}",
             f"- compile errors in Unity: {rep['compile_errors']}",
             f"- components bound to our scripts / unbound, by static scan: "
             f"{sum(v['scene'] + v['prefab'] + v['asset'] for v in rep['components_by_assembly'].values()) - rep['components_unbound_static']}"
             f" / {rep['components_unbound_static']} (plus {rep['unity_builtin_script_refs']} Unity built-in script refs)"]
    if "unity_verify" in rep:
        v = rep["unity_verify"]
        lines.append(f"- Unity: {v['components']} components in scenes and prefabs, {v['missing_script']} with a missing script")
    lines += ["", "## Components per assembly (static scan of scenes, prefabs, assets)", "",
              "| Assembly | scenes | prefabs | assets | unbound |", "|---|---|---|---|---|"]
    for a, v in rep["components_by_assembly"].items():
        lines.append(f"| {a} | {v['scene']} | {v['prefab']} | {v['asset']} | {v['unbound']} |")
    if rep["unbound_types"]:
        lines += ["", "## Unbound types (no skeleton script)", ""] + [f"- {k}: {n}" for k, n in rep["unbound_types"].items()]
    (out / "project.md").write_text("\n".join(lines) + "\n")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--no-unity", action="store_true")
    ap.add_argument("--sync-only", action="store_true")
    ap.add_argument("--audio", action="store_true")
    a = ap.parse_args(argv)
    if not a.sync_only:
        inputs.prepare(config.load(check=()).work_dir, os.environ)
    c = config.load(check=None if a.sync_only else ("base_dump", "patch_dump", "unity_editor", "assetripper", "code"))
    w = c.work_dir
    export = w / "export" / "game" / "ExportedProject"
    project = w / "project"
    reports = w / "reports"
    t = {}

    def step(name, fn):
        t0 = time.time()
        r = fn()
        t[name] = round(time.time() - t0, 1)
        return r

    if not a.sync_only:
        print("merge:", step("merge", lambda: merge.merge(c.base_dump, c.patch_dump, w / "merged")))
        if not os.environ.get("KIP_DUMMY_DLL"):
            step("dump", lambda: dump_code.run(c.patch_dump, w / "il2cpp", w))
        step("export", extract_game.main)
        r = subprocess.run([sys.executable, str(config.REPO_ROOT / "native/rebuild/skeleton/skeleton.py"), "all"],
                           capture_output=True, text=True)
        if r.returncode:
            print("skeleton:", r.stdout[-2000:], r.stderr[-2000:])
            return 1
    rebuilt = step("project", lambda: prepare_project(c, export, project, a.audio))
    print("project rebuilt:", rebuilt)
    if a.audio:
        from pipeline import audio
        step("audio", lambda: audio.build(w, project))
    # a rebuilt project (new export, audio switched on or off) has lost the import settings: do the Unity steps again
    if a.no_unity or (a.sync_only and not rebuilt):
        return 0
    rc = step("unity", lambda: import_project(c, project, reports))
    log = reports / ("unity-reimport.log" if (reports / "unity-reimport.log").is_file() and
                     (reports / "unity-reimport.log").stat().st_mtime > (reports / "unity-import.log").stat().st_mtime
                     else "unity-import.log")
    rep = compile_report.parse(log, exit_code=rc)
    compile_report.write(rep, reports)
    verified = None if rep.total else step("verify", lambda: verify(c, project, reports))
    out = project_report(c, export, project, scripts.collect(c), verified, rep, t)
    write_report(out, reports)
    print(f"unity exit {rc}; {rep.total} compile errors; scenes {out['scenes']}, prefabs {out['prefabs']}; report {reports / 'project.md'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
