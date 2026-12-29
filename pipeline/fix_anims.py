"""Convert Euler-only rotation curves of exported AnimationClips into quaternion curves.

AssetRipper writes the PS4 build's runtime Euler curves (m_EulerCurves: path, Vector3 in degrees) and leaves
m_RotationCurves without them. Unity 6 does not evaluate those Euler curves in the way Unity 5.6 did (the podium
flaps of WinnerIN.anim jump to a 180 degree pose in the first frame instead of easing from 270 to 420.3 degrees).
This moves every Euler curve into m_RotationCurves, sampled at the clip's sample rate (Hermite from the keys' slopes,
Quaternion.Euler order ZXY, sign-continuous quaternions) and empties the Euler list for that path. Idempotent.

    python3 -m pipeline.fix_anims [PROJECT_ASSETS_DIR]
"""
from __future__ import annotations

import math
import re
import sys
from pathlib import Path

KEY = re.compile(r"time: (\S+)\n\s+value: \{x: (\S+), y: (\S+), z: (\S+)\}\n\s+inSlope: \{x: (\S+), y: (\S+), z: (\S+)\}\n\s+outSlope: \{x: (\S+), y: (\S+), z: (\S+)\}")


def euler_to_quat(x: float, y: float, z: float):
    """Unity Quaternion.Euler (degrees, applied Z, X, Y)."""
    hx, hy, hz = (math.radians(v) * 0.5 for v in (x, y, z))
    sx, cx, sy, cy, sz, cz = math.sin(hx), math.cos(hx), math.sin(hy), math.cos(hy), math.sin(hz), math.cos(hz)
    return (cy * sx * cz + sy * cx * sz, sy * cx * cz - cy * sx * sz, cy * cx * sz - sy * sx * cz, cy * cx * cz + sy * sx * sz)


def hermite(t0, v0, s0, t1, v1, s1, t):
    h = t1 - t0
    u = (t - t0) / h
    u2, u3 = u * u, u * u * u
    return (2 * u3 - 3 * u2 + 1) * v0 + (u3 - 2 * u2 + u) * h * s0 + (-2 * u3 + 3 * u2) * v1 + (u3 - u2) * h * s1


def sample(keys, rate: float):
    """keys: [(t, (x,y,z), inSlope3, outSlope3)] -> [(t, quat)] at the sample rate plus the key times."""
    t_end = keys[-1][0]
    times = sorted({round(k[0], 6) for k in keys} | {round(i / rate, 6) for i in range(int(t_end * rate) + 1)})
    out, prev = [], None
    for t in times:
        if t >= t_end:
            e = keys[-1][1]
        elif t <= keys[0][0]:
            e = keys[0][1]
        else:
            i = max(j for j in range(len(keys) - 1) if keys[j][0] <= t)
            a, b = keys[i], keys[i + 1]
            e = tuple(hermite(a[0], a[1][c], a[3][c], b[0], b[1][c], b[2][c], t) for c in range(3))
        q = euler_to_quat(*e)
        if prev is not None and sum(p * v for p, v in zip(prev, q)) < 0:
            q = tuple(-v for v in q)
        prev = q
        out.append((t, q))
    return out


def fmt(v: float) -> str:
    return repr(float(f"{v:.9g}"))


def rot_entry(path: str, samples) -> str:
    lines = ["  - curve:", "      serializedVersion: 2", "      m_Curve:"]
    n = len(samples)
    for i, (t, q) in enumerate(samples):
        a, b = samples[max(i - 1, 0)], samples[min(i + 1, n - 1)]
        dt = (b[0] - a[0]) or 1.0
        sl = [(b[1][c] - a[1][c]) / dt for c in range(4)]
        sl_s = "{x: %s, y: %s, z: %s, w: %s}" % tuple(fmt(v) for v in sl)
        lines += ["      - serializedVersion: 2", f"        time: {fmt(t)}",
                  "        value: {x: %s, y: %s, z: %s, w: %s}" % tuple(fmt(v) for v in q),
                  f"        inSlope: {sl_s}", f"        outSlope: {sl_s}", "        tangentMode: 0"]
    lines += ["      m_PreInfinity: 2", "      m_PostInfinity: 2", "      m_RotationOrder: 4", f"    path: {path}"]
    return "\n".join(lines) + "\n"


def convert(text: str) -> tuple[str, int]:
    m = re.search(r"^  m_EulerCurves:\n(.*?)(?=^  m_PositionCurves:)", text, re.S | re.M)
    if not m or not m.group(1).strip():
        return text, 0
    rate_m = re.search(r"^  m_SampleRate: (\S+)", text, re.M)
    rate = float(rate_m.group(1)) if rate_m else 30.0
    entries = re.split(r"(?m)^  - curve:\n", m.group(1))[1:]
    new = []
    for e in entries:
        path = re.search(r"^    path:[ ]?(.*)$", e, re.M).group(1)
        keys = []
        for k in KEY.finditer(e):
            f = [float(v) for v in k.groups()]
            keys.append((f[0], tuple(f[1:4]), tuple(f[4:7]), tuple(f[7:10])))
        if keys:
            new.append(rot_entry(path, sample(keys, rate)))
    if not new:
        return text, 0
    text = text[:m.start(1)] + "    []\n".replace("    []\n", "") + text[m.end(1):]
    text = text.replace("  m_EulerCurves:\n", "  m_EulerCurves: []\n", 1)
    rm = re.search(r"^  m_RotationCurves:(.*?)(?=^  m_CompressedRotationCurves:)", text, re.S | re.M)
    body = rm.group(1)
    body = "\n" if body.strip() == "[]" else body
    text = text[:rm.start(1)] + body + "".join(new) + text[rm.end(1):]
    return text, len(new)


def run(assets: Path) -> dict:
    changed = {}
    for f in sorted((assets / "AnimationClip").glob("*.anim")):
        t = f.read_text()
        if "  m_EulerCurves:\n" not in t:
            continue
        t2, n = convert(t)
        if n:
            f.write_text(t2)
            changed[f.name] = n
    return changed


if __name__ == "__main__":
    root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent / "work" / "project" / "Assets"
    r = run(root)
    print(f"fix_anims: {len(r)} clips, {sum(r.values())} curves", r)
