import struct
import tempfile
import unittest
from pathlib import Path

from pipeline import build_masks as bm

GUID = {"mesh": "a" * 32, "mat": "b" * 32, "tex": "c" * 32, "shader": "d" * 32}


def mesh_text():
    verts = [(0, 0, 0), (1, 0, 0), (0, 1, 0)]
    raw = b"".join(struct.pack("<6f", *v, 0, 0, 1) for v in verts)
    raw += b"\0" * (-len(raw) % 16) + b"".join(struct.pack("<2f", v[0], v[1]) for v in verts)
    off = "    - stream: 0\n      offset: 0\n      format: 0\n      dimension: 0\n"
    ch = [(0, 0, 3), (0, 12, 3), None, (1, 0, 2), None, None, None, None]
    channels = "".join(off if c is None else f"    - stream: {c[0]}\n      offset: {c[1]}\n      format: 0\n      dimension: {c[2]}\n" for c in ch)
    return (f"  m_SubMeshes:\n  - serializedVersion: 2\n    firstByte: 0\n    indexCount: 3\n  m_BindPose: []\n  m_BoneNameHashes: \n"
            f"  m_IndexBuffer: {struct.pack('<3H', 0, 1, 2).hex()}\n  m_Skin: []\n  m_VertexData:\n    m_VertexCount: 3\n    m_Channels:\n{channels}"
            f"    _typelessdata: {raw.hex()}\n")


def prefab_text(active=1):
    return f"""%YAML 1.1
--- !u!1 &10
GameObject:
  m_Component:
  - component: {{fileID: 11}}
  - component: {{fileID: 12}}
  - component: {{fileID: 13}}
  m_Name: Hat
  m_IsActive: {active}
--- !u!4 &11
Transform:
  m_GameObject: {{fileID: 10}}
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 5, y: 1.0E-1, z: 0}}
  m_LocalScale: {{x: 2, y: 2, z: 2}}
  m_Children: []
  m_Father: {{fileID: 0}}
--- !u!33 &12
MeshFilter:
  m_Mesh: {{fileID: 4300000, guid: {GUID['mesh']}, type: 2}}
--- !u!23 &13
MeshRenderer:
  m_Enabled: 1
  m_Materials:
  - {{fileID: 2100000, guid: {GUID['mat']}, type: 2}}
  m_StaticBatchInfo:
    firstSubMesh: 0
"""


class MasksTest(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.put("Mesh/Hat.asset", mesh_text(), "mesh")
        self.put("Texture2D/Hat.png", "png", "tex")
        self.put("Resources/shaders/faceprop - blph cutout zwrite gen.shader", "", "shader")
        self.put("Material/Hat.mat", f"""Material:
  m_Shader: {{fileID: 4800000, guid: {GUID['shader']}, type: 3}}
  m_CustomRenderQueue: -1
    m_TexEnvs:
      _MainTex:
        m_Texture: {{fileID: 2800000, guid: {GUID['tex']}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Floats:
      _Cutoff: 0.4
    m_Colors:
      _Color: {{r: 0.5, g: 1, b: 1, a: 1}}
""", "mat")

    def put(self, rel, text, guid=None):
        p = self.root / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_text(text)
        if guid:
            Path(str(p) + ".meta").write_text(f"fileFormatVersion: 2\nguid: {GUID[guid]}\n")

    def items(self, active=1):
        self.put("GameObject/CowgirlHat.prefab", prefab_text(active))
        return list(bm.prefab_items(bm.Export(self.root), "CowgirlHat", "head"))

    def test_places_the_mesh_in_head_space(self):
        (item, verts, idx), = self.items()
        self.assertEqual((item["kind"], item["color"], item["cutoff"]), ("lit", [0.5, 1.0, 1.0, 1.0], 0.4))
        self.assertEqual([tuple(round(x, 5) for x in v[:3]) for v in verts], [(-5, 0.1, 0), (-7, 0.1, 0), (-5, 2.1, 0)])
        self.assertEqual(idx, [0, 2, 1])  # mirrored, so the triangles turn round
        self.assertEqual(verts[2][6:], (0.0, 0.0))  # texture from the top

    def test_leaves_out_hidden_parts(self):
        self.assertEqual(self.items(active=0), [])

    def test_build_writes_one_file_pair(self):
        self.put("GameObject/CowgirlHat.prefab", prefab_text())
        out = {}
        paths = bm.build(self.root, lambda src, rel, label: rel, lambda rel, data: (out.update({rel: data}), rel)[1])
        self.assertEqual(paths, {"COWGIRL": "art/masks/COWGIRL.json"})
        self.assertEqual(len(out["art/masks/COWGIRL.bin"]), 3 * 32 + 3 * 4)

    def test_kinds(self):
        self.assertEqual([bm.kind_of(s) for s in ("masked_mask", "faceprop - facemask a8", "faceprop - morphtex", "scientistheadgen", "")],
                         ["occluder", "paint", None, "glass", "unlit"])


if __name__ == "__main__":
    unittest.main()
