"""Build the player of the native rebuild, run it for a while and print the first exception.

Steps: sync scripts (build_project --sync-only), Unity batch build (KipBuild.BuildMac or BuildWin), run the player with
-logFile for --seconds, kill it, then print the first error/exception of the log with context and counts.
A Mac can build the Windows game too (--target win), but only runs its own.
CLI: python3 -m pipeline.run_native [--target mac|win] [--no-build] [--no-sync] [--seconds 60] [--name NAME] [--extra "-flag v"]
Logs: work/runs/native/<name>/{build.log,player.log}.
"""
from __future__ import annotations

import argparse
import json
import os
import plistlib
import re
import shlex
import shutil
import subprocess
import sys
import time
from pathlib import Path

from pipeline import build_native, config, unity

APPS = {"mac": "KnowledgeIsPower.app", "win": "KnowledgeIsPower.exe"}
UNITY_TARGETS = {"mac": ("OSXUniversal", "KipBuild.BuildMac"), "win": ("Win64", "KipBuild.BuildWin")}
LIBRARIES = {"mac": "macos-arm64", "win": "win-x64"}  # of native/kipnet
# errors that are expected in this setup (no converted audio, so Wwise cannot find its banks); skipped as "first error"
KNOWN = ("WwiseUnity: Could not locate the SoundBanks",)  # only without installed audio
FIRST = re.compile(r"(Exception|^\w*Error\b|No texture data|is not readable|Failed to|Unable to|\bCS\d{4}\b|error:|Crash!!!|Received signal SIG|DllNotFound|The referenced script)")
IGNORE = re.compile(r"^\[KipBuild\]|^Build completed|^- Finished|^Assertion failed on expression: 'Info\.")
BUILD_ERR = re.compile(r"(error CS\d+|\[KipBuild\] (FAILED|ERROR)|Build Finished, Result: Failure)")


def first_error(log: Path, pat=FIRST, ctx: int = 12, ignore=IGNORE):
    """(line number, [context lines], total matches) of the first match, or None."""
    lines = log.read_text(errors="replace").splitlines()
    hits = [i for i, l in enumerate(lines) if pat.search(l) and not (ignore and ignore.search(l))]
    if not hits:
        return None
    i = hits[0]
    return i + 1, lines[max(0, i - 2): i + ctx], len(hits)


def host_target() -> str:
    return "win" if sys.platform == "win32" else "mac"


def app_path(c: config.Config, target: str) -> Path:
    return c.work_dir / "builds" / target / APPS[target]


def build(c: config.Config, run: Path, target: str) -> bool:
    project = c.work_dir / "project"
    log = run / "build.log"
    out = app_path(c, target)
    build_target, method = UNITY_TARGETS[target]
    rc = unity.run_batch(c.unity_editor, project, ["-buildTarget", build_target, "-executeMethod", method,
                                                   "-kipBuildOut", str(out)], log)
    ok = rc == 0 and out.exists()
    print(f"build: exit {rc}, app {'present' if out.exists() else 'MISSING'} ({log})")
    if not ok:
        r = first_error(log, BUILD_ERR, 8, None)
        print("first build error:" if r else "no recognised error line; see log")
        if r:
            print(f"  line {r[0]} ({r[2]} matches)")
            print("\n".join("  " + l for l in r[1]))
    return ok


def install_page(c: config.Config, target: str) -> None:
    """PhonePage/ next to the app: the game then serves it to the phones on the local network by itself."""
    out, page = c.work_dir / "builds" / target, c.work_dir / "web-dist"
    if not (page / "index.html").is_file():
        print("no phone page: run python3 -m pipeline.build_web first")
        return
    shutil.rmtree(out / "PhonePage", ignore_errors=True)
    shutil.copytree(page, out / "PhonePage")


def build_bot(c: config.Config) -> Path:
    """native/kipnet/cmd/kipwebbot -> work/tools/kipwebbot (needs Go)."""
    out = c.work_dir / "tools" / ("kipwebbot.exe" if sys.platform == "win32" else "kipwebbot")
    out.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(["go", "build", "-o", str(out), "./cmd/kipwebbot"], cwd=c.work_dir.parent / "native" / "kipnet", check=True)
    return out


def start_bots(c: config.Config, run: Path, joinfile: Path, n: int, wait: float, p: "subprocess.Popen", delay: float = 0,
               bot_args: list[str] | None = None, answers: list[str] | None = None, seed: int = 0):
    """Wait for the join URL the game writes (-portJoinUrlFile), then start n bot phones; returns their Popen objects."""
    t0 = time.time()
    while not joinfile.is_file() and time.time() - t0 < wait and p.poll() is None:
        time.sleep(0.5)
    if not joinfile.is_file():
        print(f"bot: no join URL after {wait:g}s")
        return []
    url = joinfile.read_text().strip()
    exe = build_bot(c)
    while time.time() - t0 < delay and p.poll() is None:
        time.sleep(0.5)
    bots = []
    for i in range(n):
        log = open(run / f"bot{i}.log", "w")
        extra = [*(bot_args or [])]
        if answers:
            extra += ["-answer", answers[i % len(answers)]]
        if seed:
            extra += ["-seed", str(seed * 10 + i + 1)]
            if i:
                time.sleep(0.4)  # fixed join order = fixed slots (a longer gap lets the lobby start before the last bot joins)
        bots.append(subprocess.Popen([str(exe), "-url", url, "-ppstate", str(run / "ppstate.txt"), *extra], stdout=log, stderr=subprocess.STDOUT, stdin=subprocess.PIPE))
    print(f"bot: {n} phone(s) started at t={time.time() - t0:.0f}s, join URL {url[:60]}...")
    return bots


def run_player(c: config.Config, run: Path, seconds: float, extra: list[str], page_url: str = "", bots: int = 0, bot_delay: float = 0,
               bot_args: list[str] | None = None, answers: list[str] | None = None, res: str = "1280x720", seed: int = 0) -> Path:
    exe, awake = app_path(c, host_target()), []
    if host_target() == "mac":
        info = plistlib.loads((exe / "Contents" / "Info.plist").read_bytes())
        exe, awake = exe / "Contents" / "MacOS" / info["CFBundleExecutable"], ["caffeinate", "-d", "-i"]
    log = run / "player.log"
    argv = [*awake, str(exe), "-logFile", str(log), "-screen-width", res.split("x")[0], "-screen-height", res.split("x")[1],
            "-screen-fullscreen", "0", *extra]
    joinfile = run / "joinurl.txt"
    joinfile.unlink(missing_ok=True)
    (run / "ppstate.txt").unlink(missing_ok=True)
    if bots:
        argv += ["-portJoinUrlFile", str(joinfile)]
    env = {**os.environ, "IWYK_PAGE_HOST": "url", "IWYK_PAGE_URL": page_url} if page_url else None  # over iwyk-net.json
    p = subprocess.Popen(argv, env=env)
    t0 = time.time()
    procs = start_bots(c, run, joinfile, bots, seconds, p, bot_delay, bot_args, answers, seed) if bots else []
    while p.poll() is None and time.time() - t0 < seconds:
        time.sleep(0.5)
    for b in procs:
        b.terminate()
    for i, b in enumerate(procs):
        lines = (run / f"bot{i}.log").read_text(errors="replace").splitlines()
        kinds = sorted({json.loads(l).get("kind", "?") for l in lines if l.startswith("{")})
        print(f"bot{i}: {len(lines)} lines, kinds {kinds}; first: {lines[0][:140] if lines else '-'}")
    state = f"exited {p.returncode}" if p.poll() is not None else f"killed after {seconds:g}s"
    if p.poll() is None:
        p.terminate()
        try:
            p.wait(5)
        except subprocess.TimeoutExpired:
            p.kill()
    print(f"player: {state} ({log})")
    return log


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--target", choices=sorted(APPS), default=host_target(), help="the computer to build for (default: this one)")
    ap.add_argument("--no-build", action="store_true")
    ap.add_argument("--build-only", action="store_true", help="build the app and stop")
    ap.add_argument("--bot-delay", type=float, default=0, help="seconds after player start before the bots join")
    ap.add_argument("--bots", type=int, default=0, help="start N kipwebbot phones once the game writes its join URL")
    ap.add_argument("--bot-args", default="", help='extra kipwebbot flags for every bot (default mode already passes "-powerplays all", see --no-powerplays)')
    ap.add_argument("--no-powerplays", action="store_true", help="bots always decline power plays (-1); by default every bot gets -powerplays all so each full game exercises them, finale included")
    ap.add_argument("--bot-answers", default="", help="kipwebbot -answer per bot, comma separated and cycled: random, correct, wrong")
    ap.add_argument("--seed", type=int, default=0, help="reproducible run: -portSeed N for the game's random decisions and -seed N*10+i for bot i "
                    "(categories, answers, timings); bots then join 0.4 s apart so slots are stable. 0 = random")
    ap.add_argument("--theme", default="7,7,5", help="with --seed: -portTheme, the ScenarioColours index forced for trivia question 1, 2, 3 (7 green, 5 magenta; the reference "
                    "video has green rooms at t0125/t0126 and a magenta scoring screen at t0037); 'none' keeps the categories' own colours")
    ap.add_argument("--no-sync", action="store_true")
    ap.add_argument("--seconds", type=float, default=60)
    ap.add_argument("--name", default="latest")
    ap.add_argument("--extra", default="")
    ap.add_argument("--res", default="1280x720", help="window size WxH (the reference resolution is 1920x1080)")
    ap.add_argument("--audio", action="store_true", help="record the game audio to <run>/audio.wav and the engine trace to <run>/audio.jsonl "
                    "and install the converted audio into the project (build_project --audio); without it the game runs silent")
    ap.add_argument("--voice-lang", default="", help="force the voice language (-portVoiceLanguage, e.g. czech); default follows the game's language")
    ap.add_argument("--page-url", default="http://localhost:8777/", help="phone page address for this run ('' = as in iwyk-net.json)")
    a = ap.parse_args(argv)
    if a.target != host_target() and not a.build_only:
        ap.error(f"the {a.target} game does not run on this computer; add --build-only")
    c = config.load()
    run = c.work_dir / "runs" / "native" / a.name
    run.mkdir(parents=True, exist_ok=True)
    if not a.no_build:
        if not a.no_sync:
            subprocess.run([sys.executable, "-m", "pipeline.build_project", "--sync-only", *(["--audio"] if a.audio else [])], check=True,
                           stdout=subprocess.DEVNULL)
        lib = c.work_dir / "project" / build_native.INSTALL_REL[LIBRARIES[a.target]]
        if not lib.is_file():
            print(f"{lib.name} is missing in the project, phones could not join; see python3 -m pipeline.build_native --platform {LIBRARIES[a.target]}")
            return 1
        if not build(c, run, a.target):
            return 1
    if a.build_only:
        install_page(c, a.target)
        print("built", app_path(c, a.target))
        return 0
    shots = run / "shots"
    shutil.rmtree(shots, ignore_errors=True)
    shutil.rmtree(run / "save", ignore_errors=True)
    audio_args = ["-portAudioTrace", str(run / "audio.jsonl"), "-portAudioRecord", str(run / "audio.wav")] if a.audio else []
    if a.voice_lang:
        audio_args += ["-portVoiceLanguage", a.voice_lang]
    log = run_player(c, run, a.seconds, ["-portObserve", str(shots), *audio_args, *(["-portSeed", str(a.seed)] + ([] if a.theme == "none" else ["-portTheme", a.theme]) if a.seed else []), *shlex.split(a.extra),
                              *([] if "-portSaveDir" in a.extra else ["-portSaveDir", str(run / "save")])], a.page_url, a.bots, a.bot_delay,
                     ([] if a.no_powerplays or "-powerplays" in a.bot_args else ["-powerplays", "all"]) + shlex.split(a.bot_args), [x for x in a.bot_answers.split(",") if x], a.res, a.seed)
    if not log.is_file():
        print("no player log")
        return 1
    ev = shots / "events.log"
    if ev.is_file():
        lines = ev.read_text(errors="replace").splitlines()
        scenes = [l for l in lines if l.startswith("SCENE ")]
        errs = [i for i, l in enumerate(lines) if l.startswith("ERR ") and not any(k in l for k in KNOWN)]
        print(f"scenes loaded: {len(scenes)}" + ("; last: " + scenes[-1] if scenes else ""))
        print(f"errors/exceptions logged: {len(errs)}; screenshots: {len(list(shots.glob('*.png')))}")
        if errs:
            from pipeline import native_errors
            print("error summary (python3 -m pipeline.native_errors %s for more):" % a.name)
            for (m, fr), (n, t) in list(native_errors.summarize(ev).items())[:12]:
                if not any(k in m for k in KNOWN):
                    print(f"  {n:5d}x t={t} {m[:70]} @ {fr[:90]}")
            print("FIRST ERROR (events.log):")
            print("\n".join(l[:300] for l in lines[errs[0]: errs[0] + 14]))
            return 2
    r = first_error(log)
    if r is None:
        print("no exception or error in the player log")
        return 0
    print(f"FIRST ERROR at line {r[0]} ({r[2]} matching lines in total):")
    print("\n".join(r[1]))
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
