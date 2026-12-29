#!/usr/bin/env python3
"""Generate and compile the C# skeleton of the game's Assembly-CSharp(-firstpass).

  skeleton.py gen                  build SkelGen and emit work/native/skeleton/<Assembly>/<Namespace>/<Type>.cs
  skeleton.py gen3p                emit work/native/skeleton-3p/<Assembly>/... for the third-party assemblies (PlayMaker, TextMeshPro,
                                   Odin, SceneAnimation, ...); only the Unity project uses these, the compile loop references the DLLs
  skeleton.py compile [--json F]   compile compat + firstpass + Assembly-CSharp to work/native/skeleton/_build/*.dll
  skeleton.py all                  gen + compile --translated
  skeleton.py check FILE.cs [--asm A] [--full]
                                   compile one candidate file against the skeleton DLLs (fast, ~1 s) and print only
                                   the errors in FILE.cs. --full instead recompiles the whole assembly source with
                                   the same-named type file replaced by FILE.cs (slow, strictest).

Run from anywhere; paths are derived from this file's location.
"""
from __future__ import annotations

import argparse
import fnmatch
import glob
import json
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
sys.path.insert(0, str(REPO))
from pipeline import config  # noqa: E402

DUMMY = config.load(check=()).dummy_dll
OUT = REPO / "work" / "native" / "skeleton"
OUT3P = REPO / "work" / "native" / "skeleton-3p"
BUILD = Path(os.environ.get("KIP_SKEL_BUILD") or OUT / "_build")  # set it to compile next to another worker
SRC = config.code_dir() / "src"  # translated game code
OWN = REPO / "native" / "rebuild" / "own"  # our own code: the port and the stand-ins for third-party packages; wins over SRC
ROOTS = (SRC, OWN)
DROP = OWN / "drop.txt"  # skeleton files that are left out (one glob per line, relative to the assemblies' parent)
SKELGEN_PROJ = HERE / "SkelGen"
SKELGEN_DLL = SKELGEN_PROJ / "bin" / "Release" / "net11.0" / "SkelGen.dll"
COMPAT = HERE / "compat"

UNITY = Path(os.environ.get("KIP_UNITY_EDITOR", "/Applications/Unity/Hub/Editor/6000.6.10f1/Unity.app"))
SCRIPTING = UNITY / "Contents" / "Resources" / "Scripting"
UGUI_DLL = (UNITY / "Contents/Resources/PackageManager/ProjectTemplates/libcache/"
            "com.unity.template.urp-blank-17.2.6/ScriptAssemblies/UnityEngine.UI.dll")
TMP_DLL = UGUI_DLL.with_name("Unity.TextMeshPro.dll")  # the editor's TextMeshPro, not the game's
API48 = SCRIPTING / "UnityReferenceAssemblies" / "unity-4.8-api"
THIRD_PARTY = ["PlayMaker", "TextMeshPro-1.0.55.56.0b12", "Sirenix.OdinInspector.Attributes", "Sirenix.Serialization",
               "Sirenix.Serialization.Config", "Sirenix.Utilities", "SceneAnimation", "AnimationEventDispatcher",
               "LowLevelTTY", "SonyPS4MemorySave"]
ASSEMBLIES = ["Assembly-CSharp-firstpass", "Assembly-CSharp"]
BCL = ["mscorlib", "System", "System.Core", "System.Xml", "System.Configuration", "System.Security", "System.Xml.Linq",
       "System.Runtime.Serialization", "System.Data"]


def run(cmd, **kw):
    return subprocess.run(cmd, text=True, capture_output=True, **kw)


def find_csc() -> Path:
    dn = shutil.which("dotnet")
    if not dn:
        sys.exit("dotnet not found")
    root = Path(os.path.realpath(dn)).parent
    for pat in (str(root / "sdk/*/Roslyn/bincore/csc.dll"), str(root.parent / "libexec/sdk/*/Roslyn/bincore/csc.dll"),
                str(root / "libexec/sdk/*/Roslyn/bincore/csc.dll")):
        hits = sorted(glob.glob(pat))
        if hits:
            return Path(hits[-1])
    sys.exit("Roslyn csc.dll not found next to the dotnet SDK")


def references(extra: list[Path], third: str = "dll") -> list[str]:
    """third: "dll" = the third-party DummyDlls (SkelGen type index), "src" = KipThirdParty.dll built from the third-party
    skeletons overlaid with native/rebuild/src (what the game assemblies compile against), "none" = neither."""
    refs = [str(p) for p in sorted((SCRIPTING / "Managed" / "UnityEngine").glob("UnityEngine*.dll"))]
    refs.append(str(UGUI_DLL))
    refs += [str(API48 / f"{n}.dll") for n in BCL]
    refs += [str(p) for p in sorted((API48 / "Facades").glob("*.dll"))]
    if third in ("none", "src"):
        refs.append(str(BUILD / "KipCompat.dll"))
        refs.append(str(TMP_DLL))
    if third == "dll":
        refs += [str(DUMMY / f"{n}.dll") for n in THIRD_PARTY]
    elif third == "src":
        refs.append(str(BUILD / "KipThirdParty.dll"))
    refs += [str(p) for p in extra]
    return refs


def csc(out_dll: Path, sources: list[Path], extra_refs: list[Path], rsp: Path, name: str | None = None,
        third: str = "src"):
    lines = ["-nologo", "-target:library", "-nostdlib+", "-unsafe", "-langversion:9", "-warn:0", "-nowarn:CS0436",
             f"-out:{out_dll}", "-debug-", "-optimize-"]
    lines += [f"-r:{r}" for r in references(extra_refs, third)]
    lines += [f'"{s}"' for s in sources]
    rsp.parent.mkdir(parents=True, exist_ok=True)
    rsp.write_text("\n".join(l for l in lines if l) + "\n")
    return run(["dotnet", str(find_csc()), "-shared", f"@{rsp}"])


ERR = re.compile(r"^(?P<file>.+?)\((?P<line>\d+),(?P<col>\d+)\): (?P<sev>error|warning) (?P<code>CS\d+): (?P<msg>.*?)(?: \[.*\])?$")


def parse(out: str) -> list[dict]:
    res, seen = [], set()
    for raw in out.splitlines():
        m = ERR.match(raw.strip())
        if m and m["sev"] == "error":
            d = {"file": m["file"], "line": int(m["line"]), "col": int(m["col"]), "code": m["code"], "msg": m["msg"]}
            k = tuple(d.values())
            if k not in seen:
                seen.add(k)
                res.append(d)
        elif raw.strip().startswith("error CS") and raw.strip() not in seen:
            seen.add(raw.strip())
            res.append({"file": "", "line": 0, "col": 0, "code": raw.split()[1].rstrip(":"), "msg": raw.strip()})
    return res


def cmd_gen_build():
    r = run(["dotnet", "build", str(SKELGEN_PROJ / "SkelGen.csproj"), "-c", "Release", "-nologo", "-v", "q"])
    if r.returncode:
        sys.exit(r.stdout + r.stderr)


def cmd_gen(_a):
    cmd_gen_build()
    refs = [p for p in references([]) if not Path(p).name.startswith(("mscorlib", "netstandard"))]
    ref_args = [x for p in refs if str(p).endswith(".dll") for x in ("--ref", p)]
    r = run(["dotnet", str(SKELGEN_DLL), str(OUT)] + ref_args + [str(DUMMY / f"{a}.dll") for a in ASSEMBLIES])
    print(r.stdout.strip() + r.stderr.strip())
    if r.returncode:
        sys.exit(1)
    seeds = COMPAT / "stub_seeds.txt"
    if seeds.exists():
        r = run(["dotnet", str(SKELGEN_DLL), str(OUT), "--stub", str(DUMMY / "UnityEngine.dll"), str(seeds)])
        print(r.stdout.strip() + r.stderr.strip())
        if r.returncode:
            sys.exit(1)


def _insert_members(path: Path, members: list[str]) -> None:
    text = path.read_text()
    i = text.rindex("\t}\n}")
    path.write_text(text[:i] + "".join(f"\t\t{m}\n" for m in members) + text[i:])


def fixups_3p() -> None:
    """The dummy assemblies lack some compiler-generated explicit interface implementations, so a few third-party
    skeletons do not compile as source. Add them (signatures only) so the Unity project compiles."""
    G = "global::System.Collections.Generic."
    for name, elem in (("ImmutableList", "object"), ("ImmutableList_1", "T"), ("ImmutableList_2", "TElement")):
        f = OUT3P / "Sirenix.Utilities" / "Sirenix.Utilities" / f"{name}.cs"
        if not f.is_file():
            continue
        text = f.read_text()
        members = [f"{elem} {G}IList<{elem}>.this[int index] {{ get {{ throw null; }} set {{ throw null; }} }}",
                   f"void {G}IList<{elem}>.Insert(int index, {elem} item) {{ throw null; }}",
                   f"void {G}IList<{elem}>.RemoveAt(int index) {{ throw null; }}",
                   f"void {G}ICollection<{elem}>.Add({elem} item) {{ throw null; }}",
                   f"void {G}ICollection<{elem}>.Clear() {{ throw null; }}",
                   f"bool {G}ICollection<{elem}>.Remove({elem} item) {{ throw null; }}"]
        if "IEnumerator<" not in text.split("GetEnumerator")[0][-80:] and f"{G}IEnumerator<{elem}> GetEnumerator" not in text:
            members.append(f"{G}IEnumerator<{elem}> {G}IEnumerable<{elem}>.GetEnumerator() {{ throw null; }}")
        _insert_members(f, members)
    f = OUT3P / "Sirenix.Utilities" / "Sirenix.Utilities" / "Cache_1.cs"
    if f.is_file():
        _insert_members(f, ["void global::Sirenix.Utilities.ICache<T>.Release() { throw null; }",
                            "bool global::Sirenix.Utilities.ICache<T>.IsFree { get { throw null; } }"])
    f = OUT3P / "TextMeshPro-1.0.55.56.0b12" / "TMPro" / "TMP_InputField.cs"
    if f.is_file():  # a property accessor, not a method
        lines = [l for l in f.read_text().splitlines(True) if "ICanvasElement.get_transform()" not in l]
        f.write_text("".join(lines))


def cmd_gen3p(_a):
    """Skeletons of the third-party DummyDlls, so scenes keep their MonoBehaviour references in the Unity project.
    Separate output root: SkelGen rewrites <root>/_reports on every run."""
    cmd_gen_build()
    refs = [p for p in references([]) if not Path(p).name.startswith(("mscorlib", "netstandard"))]
    ref_args = [x for p in refs if str(p).endswith(".dll") for x in ("--ref", p)]
    r = run(["dotnet", str(SKELGEN_DLL), str(OUT3P)] + ref_args + [str(DUMMY / f"{a}.dll") for a in THIRD_PARTY])
    print(r.stdout.strip() + r.stderr.strip())
    if r.returncode:
        sys.exit(1)
    fixups_3p()


def third_sources(cand: Path | None = None) -> list[Path]:
    """Third-party skeletons (all assemblies, one compilation: KipThirdParty) with each file replaced by the translated
    one at the same relative path in native/rebuild/src, plus translated files that have no skeleton, plus compat."""
    over: dict[str, Path] = {}
    for asm in THIRD_PARTY:
        for base, tag in ((OUT3P / asm, asm), (SRC / asm, asm), (OWN / asm, asm)):
            for p in sorted(base.rglob("*.cs")) if base.is_dir() else []:
                if p.name != "_AssemblyInfo.cs":
                    over[f"{tag}/{p.relative_to(base).as_posix()}"] = p
        if cand is not None:
            for root in ROOTS:
                if cand.is_relative_to(root / asm):
                    over[f"{asm}/{cand.relative_to(root / asm).as_posix()}"] = cand
    return [over[k] for k in sorted(over) if not dropped(k, over[k])] + compat_sources()


def build_third(cand: Path | None = None, name: str = "KipThirdParty") -> tuple[list[dict], int]:
    BUILD.mkdir(parents=True, exist_ok=True)
    cerrs = build_compat()
    if cerrs:
        return cerrs, 0
    srcs = third_sources(cand)
    r = csc(BUILD / f"{name}.dll", srcs, [], BUILD / f"{name}.rsp", third="none")
    if cand is not None:
        # same as the game check: other files that do not parse would hide the candidate's errors
        for _ in range(3):
            bad = {Path(e["file"]).resolve() for e in parse(r.stdout + r.stderr)
                   if e["file"] and e["code"].startswith("CS1") and len(e["code"]) == 6
                   and Path(e["file"]).resolve() != cand and in_sources(e["file"])}
            if not bad:
                break
            print(f"note: {len(bad)} other file(s) do not parse yet; using their skeletons for this check")
            fixed = []
            for p in srcs:
                if p.resolve() in bad:
                    rel = source_rel(p)
                    p = OUT3P / rel
                if p.exists():
                    fixed.append(p)
            srcs = fixed
            r = csc(BUILD / f"{name}.dll", srcs, [], BUILD / f"{name}.rsp", third="none")
    return parse(r.stdout + r.stderr), len(srcs)


def cmd_compile3p(a):
    """Compile the third-party skeletons (translated files overlaid) together with compat against Unity only: this is
    what the Unity project does. Output work/native/skeleton/_build/KipThirdParty.dll, which the game assemblies use."""
    errs, n = build_third()
    print(f"third-party: {n} files, {len(errs)} errors")
    show(errs, a)
    sys.exit(1 if errs else 0)


# Compat stubs for Unity 5.6 APIs. Types Unity 6 removed entirely live in one shared assembly, KipCompat (as in the
# Unity project), so they keep one identity across assemblies. Types Unity 6 still has but marks obsolete(error), and
# the internal helper class, are compiled INTO each assembly instead: a source type wins over the imported Unity 6 type
# (CS0436, suppressed), which a referenced DLL could not do.
PER_ASSEMBLY_COMPAT = {"UnityEngine.GUIElement.cs", "UnityEngine.GUIText.cs", "UnityEngine.GUITexture.cs",
                       "KipCompatExtensions.cs", "ProceduralMaterial.cs"}


def _all_compat() -> list[Path]:
    hand = sorted(COMPAT.glob("*.cs"))
    names = {p.name for p in hand}  # a handwritten compat file replaces the generated one of the same name
    return hand + [p for p in sorted((OUT / "_compat").glob("*.cs")) if p.name not in names]


def compat_sources() -> list[Path]:
    return [p for p in _all_compat() if p.name in PER_ASSEMBLY_COMPAT]


def build_compat() -> list[dict]:
    srcs = [p for p in _all_compat() if p.name not in PER_ASSEMBLY_COMPAT]
    r = csc(BUILD / "KipCompat.dll", srcs + compat_sources(), [], BUILD / "KipCompat.rsp", third="bare")
    return parse(r.stdout + r.stderr)


def cmd_compile(a):
    BUILD.mkdir(parents=True, exist_ok=True)
    allerrs = {}
    extra: list[Path] = []
    errs3, n3 = build_third()
    print(f"KipThirdParty: {n3} files, {len(errs3)} errors")
    allerrs["KipThirdParty"] = errs3
    show(errs3, a)
    for asm in ASSEMBLIES:
        if getattr(a, "translated", False):
            srcs = overlay_sources(asm)  # every translated file replaces its skeleton file
            out = BUILD / f"{asm}.translated.dll"
        else:
            srcs = sorted((OUT / asm).rglob("*.cs")) + compat_sources()
            out = BUILD / f"{asm}.dll"
        r = csc(out, srcs, list(extra), BUILD / f"{asm}.rsp")
        errs = parse(r.stdout + r.stderr)
        allerrs[asm] = errs
        print(f"{asm}: {len(srcs)} files, {len(errs)} errors")
        extra.append(out)
        if errs and asm != ASSEMBLIES[-1]:
            show(errs, a)
    if a.json:
        Path(a.json).write_text(json.dumps(allerrs, indent=1))
    show(allerrs[ASSEMBLIES[-1]], a)
    sys.exit(1 if any(allerrs.values()) else 0)


def show(errs, a):
    from collections import Counter
    c = Counter(e["code"] for e in errs)
    if c:
        print("  by code:", ", ".join(f"{k}x{v}" for k, v in c.most_common(12)))
    for e in errs[: getattr(a, "limit", 15)]:
        print(f"  {e['file'].replace(str(OUT) + '/', '')}({e['line']},{e['col']}): {e['code']} {e['msg']}")


def cmd_verify(_a):
    """Compare the dummy assemblies with the compiled skeleton (types, flags, fields, field order, members)."""
    for asm in ASSEMBLIES:
        r = run(["dotnet", str(SKELGEN_DLL), str(OUT), "--diff", str(DUMMY / f"{asm}.dll"), str(BUILD / f"{asm}.dll")])
        print(r.stdout.strip() + r.stderr.strip())


def cmd_all(a):
    cmd_gen(a)
    cmd_gen3p(a)
    a.translated = True  # the bare skeleton does not fit the stand-ins for third-party packages
    cmd_compile(a)


def infer_asm(path: Path) -> str:
    parts = path.resolve().parts
    for a in THIRD_PARTY:  # native/rebuild/src/<third-party>/... or work/native/skeleton-3p/<third-party>/...
        if a in parts:
            return a
    return "Assembly-CSharp-firstpass" if "/Assembly-CSharp-firstpass/" in str(path.resolve()) else "Assembly-CSharp"


def in_sources(p) -> bool:
    return any(Path(p).resolve().is_relative_to(r) for r in ROOTS)


def source_rel(p: Path) -> Path:
    """<Assembly>/<Namespace>/<Type>.cs of a file below one of the source roots."""
    return next(p.resolve().relative_to(r) for r in ROOTS if p.resolve().is_relative_to(r))


def drop_globs() -> list[str]:
    lines = DROP.read_text().splitlines() if DROP.is_file() else []
    return [l.strip() for l in lines if l.strip() and not l.startswith("#")]


def dropped(rel: str, path: Path) -> bool:
    return not in_sources(path) and any(fnmatch.fnmatchcase(rel, g) for g in drop_globs())


def overlay_sources(asm: str, cand: Path | None = None) -> list[Path]:
    over = {p.relative_to(root / asm): p for root in ROOTS for p in sorted((root / asm).rglob("*.cs"))}
    if cand is not None:
        if in_sources(cand):
            over[Path(*source_rel(cand).parts[1:])] = cand
        else:
            for p in (OUT / asm).rglob(cand.name):
                over[p.relative_to(OUT / asm)] = cand
    srcs = [over.pop(p.relative_to(OUT / asm), p) for p in sorted((OUT / asm).rglob("*.cs"))]
    srcs = [p for p in srcs if in_sources(p) or not dropped(p.relative_to(OUT).as_posix(), p)]
    return srcs + list(over.values()) + compat_sources()


def cmd_check(a):
    # parallel translators share the build outputs (KipThirdParty.dll and the check DLLs): serialise the builds
    import fcntl
    BUILD.mkdir(parents=True, exist_ok=True)
    lock = open(BUILD / ".check.lock", "w")
    fcntl.flock(lock, fcntl.LOCK_EX)
    cand = Path(a.file).resolve()
    asm = a.asm or infer_asm(cand)
    if asm in THIRD_PARTY:
        # always the whole KipThirdParty compilation (the assemblies reference each other); errors of the candidate only
        allerrs, _n = build_third(cand, "KipThirdPartyCheck")
        infra_warning(allerrs, cand)
        errs = [e for e in allerrs if not e["file"] or Path(e["file"]).resolve() == cand]
        for e in errs:
            print(f"{e['file']}({e['line']},{e['col']}): error {e['code']}: {e['msg']}")
        print(f"{len(errs)} error(s) in {cand.name}")
        sys.exit(1 if errs else 0)
    build_third()  # game checks compile against the translated third-party code
    # build our own firstpass (translated overlay) instead of trusting the shared DLL, which other tools may rebuild
    fp = BUILD / "KipCheckFirstpass.dll"
    csc(fp, overlay_sources("Assembly-CSharp-firstpass"), [], BUILD / "KipCheckFirstpass.rsp")
    deps = [fp]
    if asm == "Assembly-CSharp":
        deps.append(BUILD / "Assembly-CSharp.dll")
    if not all(p.exists() for p in deps):
        sys.exit("skeleton DLLs missing: run `skeleton.py compile` first")
    if a.full:
        # whole assembly: every translated file in native/rebuild/src replaces the skeleton file at the same
        # relative path, and the candidate replaces its own; this avoids duplicate type identities
        srcs = overlay_sources(asm, cand)
        refs = [d for d in deps if d.name != f"{asm}.dll" and not (asm == "Assembly-CSharp-firstpass" and d == fp)]
        r = csc(BUILD / "KipCheckFull.dll", srcs, refs, BUILD / "KipCheckFull.rsp")
        # a syntax error in any other file (another agent's half-written translation) stops the compiler before it
        # type-checks anything, which would hide the candidate's errors: fall back to the skeleton for those files
        for _ in range(3):
            bad = {Path(e["file"]).resolve() for e in parse(r.stdout + r.stderr)
                   if e["file"] and e["code"].startswith("CS1") and len(e["code"]) == 6
                   and Path(e["file"]).resolve() != cand and in_sources(e["file"])}
            if not bad:
                break
            print(f"note: {len(bad)} other file(s) do not parse yet; using their skeletons for this check")
            srcs = [OUT / asm / Path(*source_rel(p).parts[1:]) if p.resolve() in bad else p for p in srcs]
            srcs = [p for p in srcs if p.exists()]
            r = csc(BUILD / "KipCheckFull.dll", srcs, refs, BUILD / "KipCheckFull.rsp")
    else:
        r = csc(BUILD / "KipCheck.dll", [cand] + compat_sources(), deps, BUILD / "KipCheck.rsp")
    allerrs = parse(r.stdout + r.stderr)
    infra_warning(allerrs, cand)
    errs = [e for e in allerrs if not e["file"] or Path(e["file"]).resolve() == cand]
    for e in errs:
        print(f"{e['file']}({e['line']},{e['col']}): error {e['code']}: {e['msg']}")
    print(f"{len(errs)} error(s) in {cand.name}")
    sys.exit(1 if errs else 0)


def infra_warning(errs: list[dict], cand: Path) -> None:
    """Errors outside native/rebuild/src (skeleton, compat stubs) break the build for everyone and can hide the
    candidate's own errors: say so loudly instead of reporting a clean file."""
    bad = [e for e in errs if e["file"] and Path(e["file"]).resolve() != cand
           and not in_sources(e["file"])]
    if bad:
        print(f"WARNING: {len(bad)} error(s) in skeleton/compat files; this check is not reliable until they are fixed:")
        for e in bad[:5]:
            print(f"  {e['file']}({e['line']},{e['col']}): {e['code']} {e['msg']}")


def main():
    ap = argparse.ArgumentParser()
    sub = ap.add_subparsers(dest="cmd", required=True)
    for n, f in (("gen", cmd_gen), ("gen3p", cmd_gen3p), ("compile3p", cmd_compile3p), ("compile", cmd_compile), ("all", cmd_all)):
        p = sub.add_parser(n)
        p.add_argument("--json")
        p.add_argument("--limit", type=int, default=15)
        p.add_argument("--translated", action="store_true", help="compile with every translated file in place")
        p.set_defaults(fn=f)
    sub.add_parser("verify").set_defaults(fn=cmd_verify)
    p = sub.add_parser("check")
    p.add_argument("file")
    p.add_argument("--asm")
    p.add_argument("--full", action="store_true")
    p.set_defaults(fn=cmd_check)
    a = ap.parse_args()
    a.fn(a)


if __name__ == "__main__":
    main()
