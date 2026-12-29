"""Runs the port's state machine runtime outside Unity: every exported machine must decode to the same parameters as the
reader in fsm_data.py, each parameter must have a field in its action, and a small machine checks the transitions."""
import json
import re
import subprocess
import tempfile
import unittest
from pathlib import Path

from pipeline.config import code_dir
from tests import fsm_data
from tests.test_port_cs import toolchain

REPO = fsm_data.REPO
OWN = REPO / "native/rebuild/own"
SRC = code_dir() / "src"
GLOBALS = fsm_data.ASSETS / "Resources/PlayMakerGlobals.asset"
ACTIONS = "Assembly-CSharp/HutongGames.PlayMaker.Actions"
# actions whose behaviour FsmTests.cs checks
CHECKED = ("AnimateFloatV2", "ArrayGetNext", "SetPosition", "SetRotation", "SetScale", "Translate")
# parameter type -> C# field types that can hold it
FIELDS = {"Boolean": {"bool"}, "Integer": {"int"}, "Float": {"float"}, "Vector2": {"Vector2"}, "String": {"string"},
          "ObjectReference": {"Animation", "Texture2D"}, "GameObject": {"GameObject"}, "Array": None, "CustomClass": None,
          "Enum": None}
VARIABLES = {"FsmFloat": "floatVariables", "FsmInt": "intVariables", "FsmBool": "boolVariables",
             "FsmString": "stringVariables", "FsmVector2": "vector2Variables", "FsmVector3": "vector3Variables",
             "FsmColor": "colorVariables", "FsmRect": "rectVariables", "FsmQuaternion": "quaternionVariables",
             "FsmGameObject": "gameObjectVariables", "FsmObject": "objectVariables",
             "FsmMaterial": "materialVariables", "FsmArray": "arrayVariables"}


def number(v):
    if isinstance(v, str):
        return float(v)
    if isinstance(v, list):
        return [number(x) for x in v]
    return v


class Expected:
    """The plain form of a parameter, as FsmTests.Plain prints it."""

    def __init__(self, variables, global_variables):
        self.scopes = (variables, global_variables)

    def variable(self, kind, node):
        use, name = str(node["useVariable"]) != "0", node["name"]  # int when stored in bytes
        if use and name:
            node = next(v for s in self.scopes for v in s[VARIABLES[kind]] if v["name"] == name)
            use = node["useVariable"] != "0"  # the variable itself is what the action gets
        if kind == "FsmArray":
            sizes = {"0": "floatValues", "3": "objectReferences", "6": "vector4Values", "11": "vector4Values",
                     "1": "intValues"}
            values = node[sizes[node["type"]]]
            return [name, len(fsm_data.ints(values) if node["type"] == "1" else values)]
        raw = node.get("value", "")
        if kind in ("FsmGameObject", "FsmObject", "FsmMaterial"):
            value = raw["fileID"]
        elif kind == "FsmString":
            value = raw
        elif kind == "FsmBool":
            value = str(raw) not in ("0", "False")
        elif isinstance(raw, dict):
            value = [number(raw[k]) for k in ("x", "y", "z", "w", "r", "g", "b", "a", "width", "height") if k in raw]
        elif isinstance(raw, list):
            value = number(raw)
        else:
            value = number(raw)
        return [name, use, value]

    def param(self, p):
        kind, v = p["type"], p["value"]
        if kind in ("Array", "CustomClass"):
            return [self.param(c) for c in v]
        if kind == "FsmEvent":
            return v or None
        if kind in ("ObjectReference", "GameObject"):
            return v["fileID"]
        if kind == "FsmOwnerDefault":
            return [int(v["ownerOption"]), self.variable("FsmGameObject", v["gameObject"])]
        if kind == "FsmEventTarget":
            return [int(v["target"]), self.variable("FsmBool", v["excludeSelf"]), self.variable("FsmString", v["fsmName"]),
                    self.variable("FsmBool", v["sendToChildren"]),
                    [int(v["gameObject"]["ownerOption"]), self.variable("FsmGameObject", v["gameObject"]["gameObject"])]]
        if kind == "FsmAnimationCurve":
            return len(v["curve"]["m_Curve"])
        if kind == "FsmProperty":
            return [v["PropertyName"], v["TargetObject"]["value"]["fileID"],
                    self.variable("FsmObject", v["ObjectParameter"])]
        if kind == "FsmVar":
            return [v["variableName"], int(v["type"]), v["useVariable"] != "0"]
        if kind in VARIABLES:
            return self.variable(kind, v)
        return v


def declared_fields(name):
    """{field: type} of the action's source and of the base classes in the runtime."""
    path = next((p for p in (root / ACTIONS / f"{name}.cs" for root in (OWN, SRC)) if p.is_file()), None)
    if path is None and name == "InvokeEventAction":
        path = SRC / "Assembly-CSharp/_global/InvokeEventAction.cs"
    if path is None:
        return None
    text = path.read_text()
    for base, extra in (("FrameAction", "public bool everyFrame;"), ("LateFrameAction", "public bool everyFrame, lateUpdate;")):
        if re.search(rf":\s*{base}\b", text):
            text += "\n" + extra
    fields = {}
    for kind, names in re.findall(r"^\s*public (?!class|enum|override|event)([\w.:]+(?:\[\])?) ([\w ,]+);", text, re.M):
        for n in names.split(","):
            fields[n.strip()] = kind.rsplit(".", 1)[-1]
    return fields


def probe_machine():
    """A machine in serialized form: a -> b (FINISHED) -> c (event sent on entry), d by a global event, a loop."""
    def plain(value):
        return {"useVariable": "0", "name": "", "value": value}

    def state(name, transitions, send="", stay=False, probe=True):
        params = [("label", 18, 0, b""), ("send", 23, 0, send.encode()), ("stay", 1, 0, bytes([stay]))]
        data, out = b"", []
        for pname, kind, pos, raw in params:
            out.append((pname, kind, len(data) if raw else pos, len(raw)))
            data += raw
        hexes = lambda values: b"".join(v.to_bytes(4, "little") for v in values).hex()
        return {"name": name, "transitions": [{"fsmEvent": {"name": e}, "toState": s} for e, s in transitions],
                "actionData": {"actionNames": ["Probe"] if probe else [], "actionEnabled": "01",
                               "actionStartIndex": hexes([0]), "fsmStringParams": [plain(name)],
                               "stringParams": [""], "byteData": data.hex(), "paramName": [p[0] for p in out],
                               "paramDataType": hexes([p[1] for p in out]), "paramDataPos": hexes([p[2] for p in out]),
                               "paramByteDataSize": hexes([p[3] for p in out])}}

    return {"dataVersion": "1", "name": "probe", "startState": "a", "RestartOnEnable": "1",
            "globalTransitions": [{"fsmEvent": {"name": "GLOBAL"}, "toState": "d"},
                                  {"fsmEvent": {"name": "LOOP"}, "toState": "e"},
                                  {"fsmEvent": {"name": "TIMER"}, "toState": "f"}],
            "states": [state("a", [("FINISHED", "b")]), state("b", [("NEXT", "c")], send="NEXT", stay=True),
                       state("c", []), state("d", [("GO", "c")], stay=True),
                       state("e", [("FINISHED", "e")], probe=False), state("f", [("TICK", "f")], stay=True)]}


@unittest.skipUnless(GLOBALS.is_file(), "no exported game in work/export")
class FsmTest(unittest.TestCase):
    def setUp(self):
        self.machines = fsm_data.load_all()
        self.globals = fsm_data._parse(fsm_data.documents(GLOBALS)["11400000"][1])

    def test_actions_have_their_fields(self):
        self.assertEqual(len(self.machines), 99)
        bad = set()
        for m in self.machines:
            for s in m["fsm"]["states"]:
                for a in fsm_data.decode_actions(s["actionData"], int(m["fsm"]["dataVersion"])):
                    name = a["name"].rsplit(".", 1)[-1]
                    fields = declared_fields(name)
                    if fields is None:
                        continue  # a game action that is only a placeholder in this repository
                    for p in a["params"]:
                        have = fields.get(p["name"])
                        kind = p["type"]
                        want = FIELDS.get(kind, {kind})
                        if have is None or want is not None and have.rstrip("[]") not in want:
                            bad.add(f"{name}.{p['name']}: {kind} into {have}")
        # the game's own data still has the name this field had before; PlayMaker skipped it too
        self.assertEqual(sorted(bad), ["GetLinkingAnswerRevealComment.FirstPlacePlayerID: FsmString into None"])

    def test_runtime_decodes_like_the_reader(self):
        tc = toolchain()
        if tc is None:
            self.skipTest("no .NET SDK")
        csc, version, refs = tc
        sources = [*sorted((OWN / "PlayMaker").rglob("*.cs")), *(OWN / ACTIONS / f"{a}.cs" for a in CHECKED), *sorted((REPO / "tests/cs_fsm").glob("*.cs"))]
        with tempfile.TemporaryDirectory() as d:
            exe, data = Path(d) / "FsmTests.dll", Path(d) / "fsm.json"
            r = subprocess.run(["dotnet", str(csc), "-nologo", "-target:exe", "-nostdlib", "-warn:0", f"-out:{exe}",
                                *[f"-r:{p}" for p in refs], *map(str, sources)], capture_output=True, text=True, timeout=60)
            self.assertEqual(r.returncode, 0, r.stdout + r.stderr)
            exe.with_suffix(".runtimeconfig.json").write_text(json.dumps(
                {"runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": version}}}))
            data.write_text(json.dumps({"globals": {k: v for k, v in self.globals.items() if not k.startswith("m_")}, "behaviour": probe_machine(),
                                        "machines": [m["fsm"] for m in self.machines]}))
            r = subprocess.run(["dotnet", str(exe), str(data)], capture_output=True, text=True, timeout=60)
        self.assertEqual(r.returncode, 0, r.stdout[-4000:] + r.stderr[-4000:])
        out = json.loads(r.stdout)
        self.assertEqual(out["errors"], [])
        self.assertEqual(out["unknown"], [], "serialized data the runtime has no field for")
        count = 0
        for m, got in zip(self.machines, out["results"], strict=True):
            fsm = m["fsm"]
            expected = Expected(fsm["variables"], self.globals["variables"])
            want = []
            for s in fsm["states"]:
                actions = fsm_data.decode_actions(s["actionData"], int(fsm["dataVersion"]))
                count += sum(len(a["params"]) for a in actions)
                want.append([s["name"], [[a["name"], a["enabled"], [[p["name"], expected.param(p)] for p in a["params"]]]
                                         for a in actions]])
            self.same(want, got, f"{m['file']} {fsm['name']}")
        self.assertGreater(count, 4000)

    def same(self, want, got, where):
        if isinstance(want, list):
            self.assertIsInstance(got, list, where)
            self.assertEqual(len(want), len(got), f"{where}: {want} != {got}")
            for i, (a, b) in enumerate(zip(want, got)):
                self.same(a, b, f"{where}[{a[0] if isinstance(a, list) and a and isinstance(a[0], str) else i}]")
        elif isinstance(want, float) and not isinstance(got, bool):
            self.assertAlmostEqual(want, got, delta=max(1e-5, abs(want) * 1e-5), msg=where)
        else:
            self.assertEqual(want, got, where)


if __name__ == "__main__":
    unittest.main()
