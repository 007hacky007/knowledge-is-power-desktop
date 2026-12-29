"""Reads the PlayMaker state machines out of the exported scenes and prefabs (test helper, standard library only)."""
import re
import struct
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
ASSETS = REPO / "work/export/game/ExportedProject/Assets"


# ---- the part of YAML that Unity writes ----
def _scalar(s):
    s = s.strip()
    if s.startswith("{"):
        return {k: v for k, v in (re.match(r"\s*([^:]+):\s*(.*?)\s*$", p).groups() for p in s[1:-1].split(",") if p.strip())}
    if s == "[]":
        return []
    if len(s) > 1 and s[0] == s[-1] == "'":
        return s[1:-1].replace("''", "'")
    if len(s) > 1 and s[0] == s[-1] == '"':
        return s[1:-1].encode("latin-1", "backslashreplace").decode("unicode_escape")
    return s


def _block(lines, i, indent):
    """Parses the block that starts at lines[i], whose entries sit at column `indent`. Returns (value, next line)."""
    is_list = lines[i][indent:indent + 2] == "- " or lines[i][indent:] == "-"
    out = [] if is_list else {}
    while i < len(lines):
        line = lines[i]
        col = len(line) - len(line.lstrip(" "))
        if col != indent or (line[col:col + 2] == "- " or line[col:] == "-") != is_list:
            break
        if is_list:
            rest = line[col + 2:]
            if re.match(r"[^\s'\"{\[][^:]*:( |$)", rest):
                lines[i] = " " * (col + 2) + rest
                v, i = _block(lines, i, col + 2)
            else:
                v, i = _scalar(rest), i + 1
            out.append(v)
            continue
        key, _, rest = line[col:].partition(":")
        rest = rest.strip()
        i += 1
        if rest:
            # a long scalar continues on more deeply indented lines
            while i < len(lines) and len(lines[i]) - len(lines[i].lstrip(" ")) > indent:
                rest += " " + lines[i].strip()
                i += 1
            out[key] = _scalar(rest)
        elif i < len(lines):
            ncol = len(lines[i]) - len(lines[i].lstrip(" "))
            if ncol > indent or (ncol == indent and lines[i][ncol:ncol + 1] == "-"):
                out[key], i = _block(lines, i, ncol)
            else:
                out[key] = ""
        else:
            out[key] = ""
    return out, i


def documents(path):
    """{fileID: (class name, body)} of one Unity text asset; only the classes the tests need are parsed."""
    text = Path(path).read_text()
    res = {}
    for m in re.finditer(r"^--- !u!\d+ &(\d+).*\n(\w+):\n((?:(?!--- ).*\n?)*)", text, re.M):
        fid, cls, body = m.groups()
        if cls in ("GameObject", "MonoBehaviour"):
            res[fid] = (cls, body)
    return res


def _parse(body):
    lines = [l for l in body.split("\n") if l.strip()]
    return _block(lines, 0, 2)[0]


def load_all():
    """Every PlayMakerFSM component of the scenes and prefabs, in a stable order."""
    res = []
    for path in sorted([*ASSETS.glob("_Scene/*.unity"), *ASSETS.glob("GameObject/*.prefab"), *ASSETS.glob("Resources/**/*.prefab")]):
        docs = documents(path)
        for fid, (cls, body) in docs.items():
            if cls != "MonoBehaviour" or "\n    actionData:" not in body and "\n  fsm:\n" not in "\n" + body:
                continue
            d = _parse(body)
            if not isinstance(d.get("fsm"), dict) or "states" not in d["fsm"]:
                continue
            go = docs.get(d["m_GameObject"]["fileID"])
            go = _parse(go[1]) if go else {}
            res.append({"file": path.relative_to(ASSETS).as_posix(), "id": fid, "go": go.get("m_Name", ""),
                        "goActive": go.get("m_IsActive", ""), "enabled": d["m_Enabled"], "fsm": d["fsm"],
                        "template": d.get("fsmTemplate", {"fileID": "0"})})
    return res


# ---- ActionData ----
TYPES = ("Integer Boolean Float String Color ObjectReference LayerMask Enum Vector2 Vector3 Vector4 Rect Array Character "
         "AnimationCurve FsmFloat FsmInt FsmBool FsmString FsmGameObject FsmOwnerDefault FunctionCall FsmAnimationCurve "
         "FsmEvent FsmObject FsmColor Unsupported GameObject FsmVector3 LayoutOption FsmRect FsmEventTarget FsmMaterial "
         "FsmTexture Quaternion FsmQuaternion FsmProperty FsmVector2 FsmTemplateControl FsmVar CustomClass FsmArray "
         "FsmEnum").split()
# parameter types that index one of the ActionData lists with paramDataPos (when they have no bytes of their own)
LISTS = {t: "fsm%sParams" % t[3:] for t in ("FsmFloat FsmInt FsmBool FsmVector2 FsmVector3 FsmColor FsmRect FsmQuaternion "
                                           "FsmString FsmObject FsmGameObject FsmOwnerDefault FsmEventTarget FsmProperty "
                                           "FsmVar FsmArray FsmEnum").split()}
LISTS.update(ObjectReference="unityObjectParams", GameObject="unityObjectParams", FunctionCall="functionCallParams",
             FsmAnimationCurve="animationCurveParams", FsmMaterial="fsmObjectParams", FsmTexture="fsmObjectParams")
# parameter types stored in byteData: struct format; Fsm* types add a use-variable flag and the variable name
BYTES = {"Integer": "i", "Boolean": "?", "Float": "f", "Enum": "i", "LayerMask": "i", "FsmInt": "i", "FsmBool": "?",
         "FsmFloat": "f", "FsmVector2": "ff", "FsmVector3": "fff", "Vector3": "fff", "Vector2": "ff", "FsmColor": "ffff",
         "Color": "ffff", "FsmRect": "ffff", "FsmQuaternion": "ffff", "Quaternion": "ffff"}


def ints(hexstr):
    b = bytes.fromhex(hexstr or "")
    return list(struct.unpack("<%di" % (len(b) // 4), b))


def decode_param(ad, i, version):
    """(type name, value) of parameter i. Values are plain Python: str, numbers, dicts."""
    kind = TYPES[ints(ad["paramDataType"])[i]]
    pos = ints(ad["paramDataPos"])[i]
    size = ints(ad["paramByteDataSize"])[i]
    data = bytes.fromhex(ad["byteData"] or "")[pos:pos + size]
    if kind in LISTS and not size:
        return kind, ad[LISTS[kind]][pos]
    if kind in BYTES:
        fmt = "<" + BYTES[kind]
        n = struct.calcsize(fmt)
        v = list(struct.unpack(fmt, data[:n]))
        v = v[0] if len(v) == 1 else v
        if not kind.startswith("Fsm"):
            return kind, v
        return kind, {"value": v, "useVariable": int(data[n]) if size > n else 0, "name": data[n + 1:].decode()}
    if kind in ("String", "FsmEvent"):
        if not size and version > 1:
            return kind, ad["stringParams"][pos]
        return kind, data.decode()
    if kind in ("Array", "CustomClass"):
        return kind, pos
    raise ValueError("unsupported parameter type " + kind)


def decode_tree(ad, i, version):
    """Parameter i with its children (array elements, fields of a custom class): (param, next index)."""
    kind, value = decode_param(ad, i, version)
    p = {"name": ad["paramName"][i], "type": kind, "value": value, "index": i}
    i += 1
    if kind in ("Array", "CustomClass"):
        sizes, names = ("arrayParamSizes", "arrayParamTypes") if kind == "Array" else ("customTypeSizes", "customTypeNames")
        count = ints(ad[sizes])[value]
        p["typeName"] = ad[names][value]
        p["value"] = []
        for _ in range(count):
            child, i = decode_tree(ad, i, version)
            p["value"].append(child)
    return p, i


def decode_actions(ad, version):
    names = ad.get("actionNames") or []
    enabled = bytes.fromhex(ad.get("actionEnabled") or "")
    starts = ints(ad.get("actionStartIndex"))
    res = []
    for a, name in enumerate(names):
        end = starts[a + 1] if a + 1 < len(starts) else len(ad.get("paramName") or [])
        params = []
        i = starts[a]
        while i < end:
            p, i = decode_tree(ad, i, version)
            params.append(p)
        res.append({"name": name, "enabled": bool(enabled[a]), "params": params})
    return res
