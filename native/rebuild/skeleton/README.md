# C# skeleton of Assembly-CSharp(-firstpass)

Compilable signature-only C# (all types, fields in original order, properties, events, method signatures, `throw null;`
bodies) generated from the Il2CppDumper dummy assemblies, so translated method bodies can be compile-checked one class
at a time against the real game API surface and the Unity 6 engine.

## Commands (repo root, python3, dotnet SDK 11, Unity 6000.6.10f1 installed)

    python3 native/rebuild/skeleton/skeleton.py all        # build SkelGen, generate (game + third-party), compile both assemblies (~6 s warm)
    python3 native/rebuild/skeleton/skeleton.py gen        # only regenerate work/native/skeleton/
    python3 native/rebuild/skeleton/skeleton.py gen3p      # third-party DummyDlls -> work/native/skeleton-3p/ (for the Unity project)
    python3 native/rebuild/skeleton/skeleton.py compile3p  # compile the third-party skeletons together as the Unity project does
    python3 native/rebuild/skeleton/skeleton.py compile    # only compile (--json F for the full error list)
    python3 native/rebuild/skeleton/skeleton.py verify     # dummy DLL vs compiled skeleton: types, flags, fields, field order, members
    python3 native/rebuild/skeleton/skeleton.py check FILE.cs          # fast single-class check, errors of FILE.cs only
    python3 native/rebuild/skeleton/skeleton.py check FILE.cs --full   # same, but recompiles all sources with the type's file replaced

`check` infers the assembly from the path (`.../Assembly-CSharp-firstpass/...` else Assembly-CSharp; override with
`--asm`). Fast mode compiles only FILE.cs against the skeleton DLLs in `work/native/skeleton/_build/`; the candidate's
types shadow the same-named skeleton types (CS0436, suppressed) and the skeleton grants InternalsVisibleTo("KipCheck"),
so internals work. Run `compile` once first. Roslyn runs through its build server (`-shared`), so a check takes
about 0.2 s warm and 0.6 s cold. Exit code 1 when there are errors.

## Third-party skeletons (Unity project only)

`gen3p` emits the same kind of skeleton for PlayMaker, TextMeshPro 1.0.55, Odin (4 assemblies), SceneAnimation,
AnimationEventDispatcher, LowLevelTTY and SonyPS4MemorySave into `work/native/skeleton-3p/`, so the scenes keep their
MonoBehaviour references in the Unity project (`python3 -m pipeline.build_project`). The compile loop does not use them
(it references the DLLs). `fixups_3p` in `skeleton.py` adds a few explicit interface members the dummies lack (Odin
`ImmutableList`/`Cache`) and removes one bad TMP member so the sources compile; `compile3p` checks that. These are
placeholders: the real packages must replace them (see the project report for which ones the scenes use).

## Layout

- `SkelGen/` - dotnet console tool (System.Reflection.Metadata, no extra packages). Reads DummyDll metadata, emits
  `work/native/skeleton/<Assembly>/<Namespace>/<Type>.cs` (`_global` for the empty namespace, generic types as `Name_N.cs`,
  nested types inside the parent's file). Also `--stub` (compat stubs) and `--diff` (verify) modes.
- `skeleton.py` - driver (gen / compile / check / verify).
- `compat/stub_seeds.txt` - Unity 5.6 types missing from Unity 6, copied as stubs from the 5.6 dummy UnityEngine.dll.
  Any `compat/*.cs` placed here is compiled in too (handwritten stubs, none needed so far).
- Generated: `work/native/skeleton/_reports/{lost_attributes,skipped,manifest}.tsv`, `_compat/`, `_build/*.dll`.

## What is and is not preserved

Preserved: type kinds, visibility, abstract/sealed/static, generics with variance and constraints, base types and
interfaces, nested types, field order and types, consts and enum values, default parameter values, `params`, `ref`/`out`,
properties (auto-property when the backing field exists, `[field: ...]` for attributes on the backing field), indexers,
events, operators, explicit interface implementations, `[Serializable]`, `[NonSerialized]` and every attribute that has
no arguments (`[SerializeField]`, `[HideInInspector]`, `[ExecuteInEditMode]`, `[OdinSerialize]`, ...).

Not preserved (the dummy DLL does not have it):
- Attribute arguments. Il2CppDumper only keeps the attribute name for attributes with arguments (`Tooltip`, `Header`,
  `Range`, `RequireComponent`, `AddComponentMenu`, `Obsolete`, `UIHint`, ...). They are not emitted; each is listed in
  `_reports/lost_attributes.tsv`. `RequireComponent` (107) matters at runtime for `AddComponent`; restore by hand.
- Compiler-generated types and members (`<X>c__Iterator0`, display classes, `<X>k__BackingField` as fields): skipped
  (`skipped.tsv`, 413 nested types). Coroutines are `IEnumerator` methods; translated bodies use C# iterators.
- Bodies, static constructors, field initialisers, `StructLayout`/`FieldOffset`.
- Base constructor arguments: a derived ctor whose base has no accessible parameterless ctor gets
  `: base(default(T), ...)` using the base ctor with fewest parameters.
- A parameter list where a later parameter lacked its default gets `= default` (CS1737 fix; one case, WwiseAudioManager.LoadWwiseBank).
- Attributes the dummy attached to the wrong member kind (`[SerializeField]` on method `PipReferences.GreyscaleMaterials`,
  `[HideInInspector]` on event `PlaygroundTrails.trailPointEvent`) are dropped (CS0592).

## Compile environment

References: Unity 6 `Scripting/Managed/UnityEngine/UnityEngine*.dll` (module DLLs + facade), `UnityEngine.UI.dll` taken from
the URP template's `ScriptAssemblies` inside the editor install, `unity-4.8-api` BCL (+ `Facades`), and the third-party
DummyDlls (PlayMaker, TextMeshPro-1.0.55, Sirenix.*, SceneAnimation, AnimationEventDispatcher, LowLevelTTY,
SonyPS4MemorySave). `-langversion:9 -unsafe`, warnings off. Override the editor with `KIP_UNITY_EDITOR=/path/Unity.app`.

## Hacks / known deviations

- Unity 6 has no `UnityEngine.GUIText/GUITexture/GUIElement` usable (obsolete-as-error) and lacks the legacy networking
  types `RPC(Attribute)`, `RPCMode`, `NetworkView`, `NetworkViewID`, `NetworkPlayer`, `NetworkMessageInfo`,
  `NetworkLogLevel` and the PS4 module (`UnityEngine.PS4.*`: PS4Input, PS4VideoPlayer, PS4ImageStream, PS4DRM, Utility).
  They are stubbed from the 5.6 dummy UnityEngine.dll and compiled into every skeleton compile (source types win over the
  imported Unity 6 types, CS0436 suppressed). Real PS4 builds will need the real PS4 module; the PlayMaker legacy network
  actions will need removal or a stub in the Unity 6 project.
- Other 5.6 vs 6 API differences only show up once method bodies call them; add types to `stub_seeds.txt` or handwritten
  stubs in `compat/`.
- Third-party code is the DummyDll binaries (signatures only); PlayMaker/TMP/Odin are not regenerated.
- Reference BCL is the .NET Framework 4.8 profile (superset of what 5.6 offered).
