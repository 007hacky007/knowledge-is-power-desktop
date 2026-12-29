"""The selfie masks: hats, glasses, hair, face paint and colour filters of the eight characters, for the phone page.

Reads the costume prefabs of the owner's own app export (<work>/export/app) and writes, for every character, one JSON
file and one binary file with its still geometry in head space (js/camera/mask-renderer.js draws them):
  lut       the character's colour table (32 slices of 32x32 side by side)
  vignette  {color, intensity, texture} of the darkened edge, if any
  points    named face points of the face-paint mesh, in the same space, to fit it to a detected face
  items     [{name, anchor, kind, texture, color, cutoff, twoSided, order, vertices: [offset, count], indices: [offset, count]}]
Head space: x to the right of the picture, y up, z towards the viewer; one unit is about 10 cm. Kinds: paint (follows the
face), occluder (only hides what is behind it), lit, unlit, glass (rim: colour of the edge). Vertices are 8 float32 (position, normal, uv), indices uint32.
"""
from __future__ import annotations

import json
import math
import re
import struct
from pathlib import Path

# Page avatar id -> (colour table and vignette name, [(prefab, attachment point)]) as the app attaches them
COSTUMES = {
    "COWGIRL": ("Cowgirl", [("CowgirlHat", "head")]),
    "GOFF": ("Princess", [("PrincessHat", "head")]),
    "HOTDOGMAN": ("HotDog", [("HotDogBackground", "background"), ("HotDog", "head"), ("HotDogMoustache", "moustache")]),
    "LOVER": ("Lover", [("LoverHair", "head"), ("LoverGlasses", "head")]),
    "MOUNTAINEER": ("Mountaineer", [("MountaineerBackground", "background"), ("MountaineerHat", "head"),
                                    ("MoutaineerMoustache", "moustache"), ("MountaineerMask", "head")]),
    "SCIENTIST": ("Scientist", [("ScientistBackground", "background"), ("ScientistHead", "head"), ("ScientistNose", "nose")]),
    "SPACEMAN": ("Spaceman", [("SpacemanBackground", "background"), ("SpaceHelmet", "head"), ("SpacemanMoustache", "moustache")]),
    "MAGICIAN": ("Wizard", [("WizardBackground", "background"), ("WizardHat", "head"), ("WizardMoustache", "moustache")]),
}
SCIENTIST_SKIN = [0.12, 0.27, 0.45, 1]
BUILTIN = "0000000000000000e000000000000000"
SPHERE, QUAD = "10207", "10210"
FORMATS = {0: ("f", 4), 1: ("e", 2), 2: ("B", 1), 3: ("b", 1)}
IDENTITY = ((1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))


def mul(a, b):
    return tuple(tuple(sum(a[r][k] * b[k][c] for k in range(4)) for c in range(4)) for r in range(4))


def point(m, p):
    return tuple(m[r][0] * p[0] + m[r][1] * p[1] + m[r][2] * p[2] + m[r][3] for r in range(3))


def direction(m, n):
    """A normal through the cofactors of the 3x3 part (right for uneven scale too)."""
    a = m
    cof = [[a[(r + 1) % 3][(c + 1) % 3] * a[(r + 2) % 3][(c + 2) % 3] - a[(r + 1) % 3][(c + 2) % 3] * a[(r + 2) % 3][(c + 1) % 3]
            for c in range(3)] for r in range(3)]
    v = [sum(cof[r][c] * n[c] for c in range(3)) for r in range(3)]
    length = math.sqrt(sum(x * x for x in v)) or 1.0
    return tuple(x / length for x in v)


def trs(t, q, s):
    x, y, z, w = q
    length = math.sqrt(x * x + y * y + z * z + w * w) or 1.0
    x, y, z, w = x / length, y / length, z / length, w / length
    r = ((1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)),
         (2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)),
         (2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)))
    return tuple(tuple(r[i][j] * s[j] for j in range(3)) + (t[i],) for i in range(3)) + ((0, 0, 0, 1),)


def numbers(text: str, key: str) -> list[float]:
    m = re.search(re.escape(key) + r": \{([^}]*)\}", text)
    return [float(x) for x in re.findall(r": ([-+\d.eE]+)", m[1])] if m else []


class Mesh:
    def __init__(self, text: str):
        self.submeshes = [(int(a), int(b)) for a, b in re.findall(r"firstByte: (\d+)\s+indexCount: (\d+)", text)]
        data = bytes.fromhex(re.search(r"m_IndexBuffer: ([0-9a-f]*)", text)[1])
        wide = re.search(r"m_IndexFormat: (\d)", text)
        self.index_size = 4 if wide and wide[1] == "1" else 2
        self.indices = struct.unpack(f"<{len(data) // self.index_size}{'I' if self.index_size == 4 else 'H'}", data)
        count = int(re.search(r"m_VertexCount: (\d+)", text)[1])
        channels = [tuple(map(int, c)) for c in
                    re.findall(r"- stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)", text)]
        raw = bytes.fromhex(re.search(r"_typelessdata: ([0-9a-f]*)", text)[1])
        starts, pos = {}, 0
        for stream in range(max(c[0] for c in channels) + 1):
            used = [c for c in channels if c[0] == stream and c[3]]
            stride = max((c[1] + FORMATS[c[2]][1] * c[3] for c in used), default=0)
            stride = (stride + 3) & ~3
            starts[stream] = (pos, stride)
            pos = (pos + stride * count + 15) & ~15

        def read(i, dim):
            stream, offset, fmt, n = channels[i]
            if n < dim:
                return None
            start, stride = starts[stream]
            return [struct.unpack_from(f"<{dim}{FORMATS[fmt][0]}", raw, start + v * stride + offset) for v in range(count)]

        self.positions = read(0, 3)
        self.normals = read(1, 3) or [(0.0, 0.0, 1.0)] * count
        self.uvs = read(3, 2) or [(0.0, 0.0)] * count
        poses = [float(x) for x in re.findall(r"e[0-3][0-3]: ([-+\d.eE]+)", text.split("m_BindPose:")[1].split("m_BoneNameHashes")[0])]
        self.bind = [tuple(tuple(poses[k + r * 4:k + r * 4 + 4]) for r in range(4)) for k in range(0, len(poses), 16)]
        skin = text.split("m_Skin:")[1] if "m_Skin:" in text else ""
        w = [float(x) for x in re.findall(r"weight\[\d\]: ([-+\d.eE]+)", skin)]
        b = [int(x) for x in re.findall(r"boneIndex\[\d\]: (\d+)", skin)]
        self.skin = [[(b[k + i], w[k + i]) for i in range(4) if w[k + i] > 0] for k in range(0, len(w), 4)]

    @classmethod
    def sphere(cls, n=16):
        m = cls.__new__(cls)
        m.positions, m.normals, m.uvs, m.indices, m.bind, m.skin, m.index_size = [], [], [], [], [], [], 2
        for i in range(n + 1):
            for j in range(2 * n + 1):
                a, b = math.pi * i / n, math.pi * j / n
                v = (math.sin(a) * math.cos(b), math.cos(a), math.sin(a) * math.sin(b))
                m.positions.append(tuple(x * 0.5 for x in v))
                m.normals.append(v)
                m.uvs.append((j / (2 * n), 1 - i / n))
                if i < n and j < 2 * n:
                    k = i * (2 * n + 1) + j
                    m.indices += [k, k + 1, k + 2 * n + 1, k + 1, k + 2 * n + 2, k + 2 * n + 1]
        m.submeshes = [(0, len(m.indices))]
        return m

    @classmethod
    def quad(cls):
        m = cls.__new__(cls)
        m.positions = [(-0.5, -0.5, 0), (0.5, 0.5, 0), (0.5, -0.5, 0), (-0.5, 0.5, 0)]
        m.normals = [(0, 0, -1)] * 4
        m.uvs = [(0, 0), (1, 1), (1, 0), (0, 1)]
        m.indices, m.submeshes, m.bind, m.skin, m.index_size = [0, 1, 2, 1, 0, 3], [(0, 6)], [], [], 2
        return m


class Export:
    """The parts of the app export the masks need, looked up by asset id."""

    def __init__(self, assets: Path):
        self.assets = Path(assets)
        self.by_guid: dict[str, Path] = {}
        for folder in ("Mesh", "Material", "Texture2D", "Shader", "Resources/shaders", "GameObject"):
            for meta in (self.assets / folder).rglob("*.meta"):
                m = re.search(r"^guid: (\w+)", meta.read_text(errors="replace"), re.M)
                if m:
                    self.by_guid[m[1]] = meta.with_suffix("")
        self.meshes: dict[str, Mesh] = {}

    def mesh(self, file_id: str, guid: str) -> Mesh | None:
        if guid == BUILTIN:
            return {SPHERE: Mesh.sphere, QUAD: Mesh.quad}.get(file_id, lambda: None)()
        if guid not in self.meshes and guid in self.by_guid:
            self.meshes[guid] = Mesh(self.by_guid[guid].read_text())
        return self.meshes.get(guid)

    def material(self, guid: str) -> dict | None:
        path = self.by_guid.get(guid)
        if not path or path.suffix != ".mat":
            return None
        text = path.read_text()
        shader = self.by_guid.get((re.search(r"m_Shader: \{fileID: -?\d+, guid: (\w+)", text) or [0, ""])[1])
        textures, tiling = {}, {}
        for name, body in re.findall(r"(_\w+):\s+(m_Texture:.*?m_Offset: \{[^}]*\})", text, re.S):
            g = re.search(r"guid: (\w+)", body)
            if g and g[1] in self.by_guid:
                textures[name] = self.by_guid[g[1]]
                tiling[name] = numbers(body, "m_Scale") + numbers(body, "m_Offset")
        colors = {n: [float(x) for x in re.findall(r": ([-+\d.eE]+)", c)] for n, c in re.findall(r"(_\w+): \{(r: [^}]*)\}", text)}
        floats = {n: float(v) for n, v in re.findall(r"^ +(_\w+): ([-+\d.eE]+)$", text, re.M)}
        queue = re.search(r"m_CustomRenderQueue: (-?\d+)", text)
        return {"name": path.stem, "shader": shader.stem.lower() if shader else "", "textures": textures, "tiling": tiling,
                "colors": colors, "floats": floats, "queue": int(queue[1]) if queue else -1}


def kind_of(shader: str) -> str | None:
    if shader == "masked_mask" or "depthgeom" in shader:
        return "occluder"
    if "facemask" in shader or shader == "scientistmask":
        return "paint"
    if "morphtex" in shader:
        return None  # stretches the camera picture: not rebuilt
    if not shader:
        return "unlit"  # one of Unity's own shaders: the painted background walls
    if shader.startswith("scientisthead"):
        return "glass"
    return "unlit" if "unlit" in shader or "additive" in shader else "lit"


def prefab_items(export: Export, prefab: str, anchor: str):
    """Yields (item, vertices, indices) for every visible mesh, and {"points": ...} for the face-paint skeleton."""
    text = (export.assets / "GameObject" / f"{prefab}.prefab").read_text()
    docs = {}
    for d in re.split(r"^--- !u!", text, flags=re.M)[1:]:
        h = re.match(r"(\d+) &(-?\d+)", d)
        docs[h[2]] = (int(h[1]), d)
    world, active, transform_of, order = {}, {}, {}, []

    def walk(t, parent, on):
        d = docs[t][1]
        go = re.search(r"m_GameObject: \{fileID: (-?\d+)", d)[1]
        world[t] = mul(parent, trs(numbers(d, "m_LocalPosition"), numbers(d, "m_LocalRotation"), numbers(d, "m_LocalScale")))
        active[t] = on and "m_IsActive: 1" in docs[go][1]
        transform_of[go] = t
        order.append((t, go))
        for c in re.findall(r"fileID: (-?\d+)", re.search(r"m_Children:(.*?)m_Father", d, re.S)[1]):
            walk(c, world[t], active[t])

    for t, (cls, d) in docs.items():
        if cls in (4, 224) and "m_Father: {fileID: 0}" in d:
            walk(t, IDENTITY, True)
    points = {}
    for t, go in order:
        if not active[t]:
            continue
        name = re.search(r"m_Name: (.*)", docs[go][1])[1]
        parts = {docs[c][0]: docs[c][1] for c in re.findall(r"component: \{fileID: (-?\d+)", docs[go][1])}
        if re.match(r"(Eye|Mouth|Nose|Jaw)_", name):
            x, y, z = (world[t][r][3] for r in range(3))
            points[name] = [round(-x, 5), round(y, 5), round(z, 5)]
        renderer = parts.get(137) or parts.get(23)
        if not renderer or "m_Enabled: 1" not in renderer or name.startswith("AtomTrail"):  # the trails only made sense moving
            continue
        ref = re.search(r"m_Mesh: \{fileID: (-?\d+), guid: (\w+)", parts.get(137) or parts.get(33) or "")
        mesh = export.mesh(ref[1], ref[2]) if ref else None
        if not mesh:
            continue
        mats = [export.material(g) for g in re.findall(r"guid: (\w+)", re.search(r"m_Materials:(.*?)m_\w+:", renderer, re.S)[1])]
        bones = re.findall(r"fileID: (-?\d+)", re.search(r"m_Bones:(.*?)m_\w+:", renderer, re.S)[1]) if 137 in parts else []
        if mesh.skin and mesh.bind and len(bones) == len(mesh.bind):
            joint = [mul(world[b], m) if b in world else world[t] for b, m in zip(bones, mesh.bind)]
            verts, norms = [], []
            for p, n, infl in zip(mesh.positions, mesh.normals, mesh.skin):
                m = tuple(tuple(sum(w * joint[b][r][c] for b, w in infl) for c in range(4)) for r in range(4))
                verts.append(point(m, p))
                norms.append(direction(m, n))
        else:
            verts = [point(world[t], p) for p in mesh.positions]
            norms = [direction(world[t], n) for n in mesh.normals]
        for i, (first, count) in enumerate(mesh.submeshes):
            mat = mats[min(i, len(mats) - 1)] if mats else None
            kind = kind_of(mat["shader"]) if mat else None
            if kind == "unlit" and not mat["textures"].get("_MainTex"):
                kind = None
            if not kind:
                continue
            idx = mesh.indices[first // mesh.index_size:first // mesh.index_size + count]
            remap = {v: k for k, v in enumerate(sorted(set(idx)))}
            sx, sy, ox, oy = (mat["tiling"].get("_MainTex") or [1, 1, 0, 0])
            data = [(-verts[v][0], verts[v][1], verts[v][2], -norms[v][0], norms[v][1], norms[v][2],
                     mesh.uvs[v][0] * sx + ox, 1 - (mesh.uvs[v][1] * sy + oy)) for v in remap]
            flipped = [remap[idx[k + j]] for k in range(0, len(idx) - 2, 3) for j in (0, 2, 1)]
            color = mat["colors"].get("_Color") or mat["colors"].get("_Colour") or [1, 1, 1, 1]
            if kind == "glass":
                color = [c ** (1 / 2.2) for c in mat["colors"]["_ColourExternal"][:3]] + [1]
            if mat["shader"] == "scientistmask":  # the face shows only at the mouth, the rest takes the colour of the glass head
                color = SCIENTIST_SKIN
            rim = {"rim": [round(c ** (1 / 2.2), 4) for c in mat["colors"]["_ColourRim"][:3]]} if kind == "glass" else {}
            yield {**rim, "name": name, "anchor": anchor, "kind": kind, "material": mat["name"], "shader": mat["shader"],
                   "color": [round(c, 4) for c in color], "cutoff": mat["floats"].get("_Cutoff", 0.5) if "cutout" in mat["shader"] else 0,
                   "shine": round(mat["floats"].get("_Shine", 0), 3), "spec": [round(c, 3) for c in mat["colors"].get("_SpecColor", [0, 0, 0, 1])][:3],
                   "queue": mat["queue"], "source": mat["textures"].get("_MainTex")}, data, flipped
    if len(points) > 20:
        yield {"points": points}, None, None


def build(assets: Path, copy, write) -> dict:
    """{AVATAR_ID: relative path of its JSON}. copy(source, rel, label) copies one picture into the page and returns rel;
    write(rel, bytes) writes a file and returns rel."""
    export = Export(assets)
    result, docs = {}, {}
    for avatar, (look, prefabs) in COSTUMES.items():
        doc = {"items": [], "points": {}}
        blob = bytearray()
        for prefab, anchor in prefabs:
            if not (export.assets / "GameObject" / f"{prefab}.prefab").is_file():
                continue
            for item, verts, idx in prefab_items(export, prefab, anchor):
                if verts is None:
                    doc["points"] = item["points"]
                    continue
                source = item.pop("source")
                item["texture"] = copy(source, f"art/masks/{source.name}", f"Texture2D/{source.name}") if source and item["kind"] != "occluder" else None
                item["vertices"] = [len(blob), len(verts)]
                for v in verts:
                    blob += struct.pack("<8f", *v)
                item["indices"] = [len(blob), len(idx)]
                blob += struct.pack(f"<{len(idx)}I", *idx)
                doc["items"].append(item)
        if not doc["items"]:
            continue
        lut = export.assets / "Texture2D" / f"LUT_{look}.png"
        doc["lut"] = copy(lut, f"art/masks/{lut.name}", f"Texture2D/{lut.name}") if lut.is_file() else None
        vignette = next((g for g, f in export.by_guid.items() if f.name.lower() == f"{look}vignette.mat".lower()), None)
        if vignette:
            mat = export.material(vignette)
            tex = mat["textures"].get("_MainTex")
            doc["vignette"] = {"color": mat["colors"].get("_VignetteColour", [0, 0, 0, 1]), "intensity": mat["floats"].get("_Intensity", 1),
                               "texture": copy(tex, f"art/masks/{tex.name}", f"Texture2D/{tex.name}") if tex else None}
        doc["bin"] = write(f"art/masks/{avatar}.bin", bytes(blob))
        docs[avatar] = doc
    # the closed costumes have no face paint, but sit on the same standard head
    head = next((d["points"] for d in docs.values() if d["points"]), {})
    for avatar, doc in docs.items():
        doc["points"] = doc["points"] or head
        result[avatar] = write(f"art/masks/{avatar}.json", json.dumps(doc, separators=(",", ":")).encode())
    return result
