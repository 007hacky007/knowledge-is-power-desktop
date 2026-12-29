// SkelGen: emits compilable C# skeletons (signatures only, throwing bodies) from Il2CppDumper dummy assemblies.
// Usage: SkelGen <outRoot> <assembly.dll> [<assembly.dll> ...]
// Output: <outRoot>/<Assembly>/<Namespace>/<Type>.cs  plus <outRoot>/_reports/*.tsv
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;

if (args.Length < 2) { Console.Error.WriteLine("usage: SkelGen <outRoot> <dll>..."); return 2; }
var outRoot = args[0];
var reports = new Reports();
var refPaths = new List<string>();
var rest = new List<string>();
for (int i = 1; i < args.Length; i++) { if (args[i] == "--ref") refPaths.Add(args[++i]); else rest.Add(args[i]); }
args = new[] { args[0] }.Concat(rest).ToArray();
TypeIndex.AddRange(refPaths);
if (args[1] == "--diff") return Diff.Run(args[2], args[3]);
if (args[1] == "--stub")
{
    // SkelGen <outRoot> --stub <dummy.dll> <seedsFile>: emit the listed top-level types of a dummy assembly into <outRoot>/_compat
    var g0 = new AsmGen(args[2], outRoot, reports);
    g0.RunStub(File.ReadAllLines(args[3]).Select(l => l.Split('#')[0].Trim()).Where(l => l.Length > 0).ToHashSet());
    return 0;
}
TypeIndex.AddRange(args.Skip(1));
foreach (var dll in args.Skip(1))
{
    var g = new AsmGen(dll, outRoot, reports);
    g.Run();
}
reports.Write(Path.Combine(outRoot, "_reports"));
return 0;


// Index of type definitions across reference assemblies, used to pick a base-class constructor for `: base(...)`.
static class TypeIndex
{
    public sealed record Entry(MetadataReader R, TypeDefinitionHandle H, string Asm);
    static readonly Dictionary<string, Entry> map = new();
    static readonly List<string> pending = new();
    public static void AddRange(IEnumerable<string> paths) => pending.AddRange(paths);
    static void Load()
    {
        foreach (var p in pending)
        {
            try
            {
                var pe = new PEReader(File.OpenRead(p));
                if (!pe.HasMetadata) continue;
                var r = pe.GetMetadataReader();
                var an = r.GetString(r.GetAssemblyDefinition().Name);
                foreach (var h in r.TypeDefinitions)
                {
                    var key = Key(r, h);
                    if (key != null) map.TryAdd(key, new Entry(r, h, an));
                }
            }
            catch { }
        }
        pending.Clear();
    }
    static string Key(MetadataReader r, TypeDefinitionHandle h)
    {
        var segs = new List<string>(); var cur = h; string ns;
        while (true)
        {
            var t = r.GetTypeDefinition(cur);
            segs.Insert(0, r.GetString(t.Name));
            var d = t.GetDeclaringType();
            if (d.IsNil) { ns = r.GetString(t.Namespace); break; }
            cur = d;
        }
        return (ns.Length > 0 ? ns + "." : "") + string.Join('.', segs);
    }
    public static Entry Find(string raw)
    {
        if (pending.Count > 0) Load();
        var k = raw.Replace("global::", "").Replace("@", "");
        return map.TryGetValue(k, out var e) ? e : null;
    }
}

sealed class Reports
{
    public List<string> Lost = new(), Skipped = new(), Manifest = new();
    public void Write(string dir)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, "lost_attributes.tsv"), Lost.Prepend("assembly\ttype\tmember\tattribute"));
        File.WriteAllLines(Path.Combine(dir, "skipped.tsv"), Skipped.Prepend("assembly\ttype\tmember\treason"));
        File.WriteAllLines(Path.Combine(dir, "manifest.tsv"), Manifest.Prepend("assembly\ttype\tfile"));
    }
}

sealed class Ctx
{
    public string[] TP = Array.Empty<string>();
    public string[] MP = Array.Empty<string>();
}

static class K
{
    static readonly HashSet<string> kw = new(("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '));
    public static string Id(string s) => kw.Contains(s) ? "@" + s : s;
    public static bool Bad(string s) => s.Length == 0 || s.Contains('<') || s.Contains('>');
}

sealed class Prov : ISignatureTypeProvider<string, Ctx>
{
    readonly MetadataReader r;
    public Prov(MetadataReader r) { this.r = r; }

    public string GetPrimitiveType(PrimitiveTypeCode c) => c switch
    {
        PrimitiveTypeCode.Boolean => "bool", PrimitiveTypeCode.Byte => "byte", PrimitiveTypeCode.SByte => "sbyte",
        PrimitiveTypeCode.Char => "char", PrimitiveTypeCode.Int16 => "short", PrimitiveTypeCode.UInt16 => "ushort",
        PrimitiveTypeCode.Int32 => "int", PrimitiveTypeCode.UInt32 => "uint", PrimitiveTypeCode.Int64 => "long",
        PrimitiveTypeCode.UInt64 => "ulong", PrimitiveTypeCode.Single => "float", PrimitiveTypeCode.Double => "double",
        PrimitiveTypeCode.String => "string", PrimitiveTypeCode.Object => "object",
        PrimitiveTypeCode.IntPtr => "global::System.IntPtr", PrimitiveTypeCode.UIntPtr => "global::System.UIntPtr",
        PrimitiveTypeCode.TypedReference => "global::System.TypedReference", PrimitiveTypeCode.Void => "void",
        _ => "object"
    };

    // Raw names keep the `N arity suffix on each segment; GetGenericInstantiation consumes them.
    public string DefRaw(TypeDefinitionHandle h)
    {
        var segs = new List<string>();
        var cur = h; string ns;
        while (true)
        {
            var t = r.GetTypeDefinition(cur);
            segs.Insert(0, K.Id(r.GetString(t.Name)));
            var d = t.GetDeclaringType();
            if (d.IsNil) { ns = r.GetString(t.Namespace); break; }
            cur = d;
        }
        return Qual(ns, segs);
    }

    static string Qual(string ns, List<string> segs)
    {
        var sb = new StringBuilder("global::");
        if (ns.Length > 0) sb.Append(string.Join('.', ns.Split('.').Select(K.Id))).Append('.');
        sb.Append(string.Join('.', segs));
        return sb.ToString();
    }

    public string RefRaw(TypeReferenceHandle h)
    {
        var segs = new List<string>();
        string ns;
        var cur = h;
        while (true)
        {
            var t = r.GetTypeReference(cur);
            segs.Insert(0, K.Id(r.GetString(t.Name)));
            if (t.ResolutionScope.Kind == HandleKind.TypeReference) { cur = (TypeReferenceHandle)t.ResolutionScope; continue; }
            ns = r.GetString(t.Namespace);
            break;
        }
        var s = Qual(ns, segs);
        return s == "global::System.Object" ? "object" : s == "global::System.String" ? "string" : s;
    }

    public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle h, byte k) => DefRaw(h);
    public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle h, byte k) => RefRaw(h);
    public string GetTypeFromSpecification(MetadataReader reader, Ctx ctx, TypeSpecificationHandle h, byte k)
        => reader.GetTypeSpecification(h).DecodeSignature(this, ctx);
    public string GetSZArrayType(string e) => e + "[]";
    public string GetArrayType(string e, ArrayShape s) => e + "[" + new string(',', s.Rank - 1) + "]";
    public string GetByReferenceType(string e) => "ref " + e;
    public string GetPointerType(string e) => e + "*";
    public string GetPinnedType(string e) => e;
    public string GetModifiedType(string m, string u, bool req) => u;
    public string GetFunctionPointerType(MethodSignature<string> s) => "global::System.IntPtr";
    public string GetGenericMethodParameter(Ctx c, int i) => i < c.MP.Length ? c.MP[i] : "TM" + i;
    public string GetGenericTypeParameter(Ctx c, int i) => i < c.TP.Length ? c.TP[i] : "TT" + i;

    public string GetGenericInstantiation(string generic, ImmutableArray<string> args)
    {
        var parts = generic.Split('.');
        int ai = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            var m = Regex.Match(parts[i], "^(.*)`(\\d+)$");
            if (!m.Success) continue;
            int n = int.Parse(m.Groups[2].Value);
            var take = new List<string>();
            for (int j = 0; j < n && ai < args.Length; j++) take.Add(args[ai++]);
            parts[i] = m.Groups[1].Value + "<" + string.Join(", ", take) + ">";
        }
        return string.Join('.', parts);
    }

    public string Entity(EntityHandle h, Ctx ctx)
    {
        switch (h.Kind)
        {
            case HandleKind.TypeDefinition: return DefRaw((TypeDefinitionHandle)h);
            case HandleKind.TypeReference: return RefRaw((TypeReferenceHandle)h);
            case HandleKind.TypeSpecification: return r.GetTypeSpecification((TypeSpecificationHandle)h).DecodeSignature(this, ctx);
        }
        return "object";
    }
}

sealed class AsmGen
{
    readonly string dllPath, outRoot;
    readonly Reports rep;
    readonly PEReader pe;
    readonly MetadataReader r;
    readonly Prov prov;
    readonly string asm;
    readonly HashSet<string> usedPaths = new(StringComparer.OrdinalIgnoreCase);
    int types;
    bool stub;

    static readonly HashSet<string> SkipAttr = new() {
        "TokenAttribute","AddressAttribute","FieldOffsetAttribute","MetadataOffsetAttribute","AttributeAttribute",
        "DebuggerHiddenAttribute","DebuggerStepThroughAttribute","CompilerGeneratedAttribute","ExtensionAttribute",
        "ParamArrayAttribute","DefaultMemberAttribute","SerializableAttribute","NonSerializedAttribute",
        "IteratorStateMachineAttribute","AsyncStateMachineAttribute","DebuggerBrowsableAttribute" };

    public AsmGen(string dll, string outRoot, Reports rep)
    {
        dllPath = dll; this.outRoot = outRoot; this.rep = rep;
        pe = new PEReader(File.OpenRead(dll));
        r = pe.GetMetadataReader();
        prov = new Prov(r);
        asm = r.GetString(r.GetAssemblyDefinition().Name);
    }

    public void Run()
    {
        var dir = Path.Combine(outRoot, asm);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "_AssemblyInfo.cs"),
            "using System.Runtime.CompilerServices;\n[assembly: InternalsVisibleTo(\"KipCheck\")]\n");
        foreach (var h in r.TypeDefinitions) EmitTop(h, dir, null);
        Console.WriteLine($"{asm}: {types} top-level types");
    }


    public void RunStub(HashSet<string> wanted)
    {
        stub = true;
        var dir = Path.Combine(outRoot, "_compat");
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir, "*.cs")) File.Delete(f);
        foreach (var h in r.TypeDefinitions) EmitTop(h, dir, wanted);
        Console.WriteLine($"compat stubs: {types} types from {asm}");
    }

    void EmitTop(TypeDefinitionHandle h, string dir, HashSet<string> wanted)
    {
        var t = r.GetTypeDefinition(h);
        if (!t.GetDeclaringType().IsNil) return;
        var name = r.GetString(t.Name);
        var ns = r.GetString(t.Namespace);
        if (wanted != null && !wanted.Contains(ns.Length > 0 ? ns + "." + name : name) && !wanted.Contains(ns + ".*")) return;
        if (name == "<Module>" || K.Bad(name.Replace("`", ""))) { rep.Skipped.Add($"{asm}\t{name}\t\ttop-level compiler-generated"); return; }
        var sb = new StringBuilder();
        sb.Append("// generated by SkelGen from DummyDll. Do not edit.\n");
        int ind = 0;
        if (ns.Length > 0) { sb.Append("namespace ").Append(string.Join('.', ns.Split('.').Select(K.Id))).Append("\n{\n"); ind = 1; }
        EmitType(sb, h, ind);
        if (ns.Length > 0) sb.Append("}\n");
        var folder = wanted != null ? dir : Path.Combine(dir, ns.Length > 0 ? ns : "_global");
        Directory.CreateDirectory(folder);
        var fn = (wanted != null && ns.Length > 0 ? ns + "." : "") + name.Replace('`', '_');
        var rel = Path.Combine(folder, fn + ".cs");
        int k = 2;
        while (!usedPaths.Add(rel)) rel = Path.Combine(folder, fn + "__" + k++ + ".cs");
        File.WriteAllText(rel, sb.ToString());
        if (wanted == null) rep.Manifest.Add($"{asm}\t{(ns.Length > 0 ? ns + "." : "")}{name}\t{Path.GetRelativePath(outRoot, rel)}");
        types++;
    }

    // ---------- helpers ----------
    string Nm(StringHandle h) => r.GetString(h);
    static string Pad(int n) => new string('\t', n);

    static int Rank(MethodAttributes a) => (a & MethodAttributes.MemberAccessMask) switch
    {
        MethodAttributes.Public => 5, MethodAttributes.FamORAssem => 4, MethodAttributes.Family => 3,
        MethodAttributes.Assembly => 2, MethodAttributes.FamANDAssem => 1, _ => 0
    };
    static string AccessWord(int rank) => rank switch { 5 => "public", 4 => "protected internal", 3 => "protected", 2 => "internal", 1 => "private protected", _ => "private" };

    Ctx TypeCtx(TypeDefinition t)
    {
        var names = t.GetGenericParameters().Select(h => r.GetGenericParameter(h)).OrderBy(g => g.Index).Select(g => K.Id(Nm(g.Name))).ToArray();
        return new Ctx { TP = names };
    }

    string AttrTypeName(CustomAttribute ca, out bool ctorHasParams)
    {
        ctorHasParams = false;
        EntityHandle parent;
        if (ca.Constructor.Kind == HandleKind.MemberReference)
        {
            var mr = r.GetMemberReference((MemberReferenceHandle)ca.Constructor);
            parent = mr.Parent;
            var sig = mr.DecodeMethodSignature(prov, new Ctx());
            ctorHasParams = sig.ParameterTypes.Length > 0;
        }
        else
        {
            var md = r.GetMethodDefinition((MethodDefinitionHandle)ca.Constructor);
            parent = md.GetDeclaringType();
            ctorHasParams = md.DecodeSignature(prov, new Ctx()).ParameterTypes.Length > 0;
        }
        return prov.Entity(parent, new Ctx());
    }

    static string ShortAttr(string full) { var i = full.LastIndexOf('.'); return i >= 0 ? full[(i + 1)..] : full; }

    static readonly HashSet<string> FieldOnlyAttr = new() { "SerializeField", "HideInInspector", "OdinSerializeAttribute", "OdinSerialize" };

    List<string> Attrs(CustomAttributeHandleCollection cas, string typeName, string member, string prefix = "", bool field = false)
    {
        var res = new List<string>();
        if (stub) return res;
        foreach (var h in cas)
        {
            var ca = r.GetCustomAttribute(h);
            string full;
            bool hasParams;
            try { full = AttrTypeName(ca, out hasParams); } catch { continue; }
            var sn = ShortAttr(full);
            if (sn == "AttributeAttribute")
            {
                // Il2CppDumper keeps only the attribute name for attributes with arguments.
                var b = r.GetBlobReader(ca.Value); b.ReadUInt16(); int named = b.ReadUInt16();
                for (int i = 0; i < named; i++)
                {
                    b.ReadByte(); b.ReadByte(); var pn = b.ReadSerializedString(); var pv = b.ReadSerializedString();
                    if (pn == "Name" && !SkipAttr.Contains(pv.EndsWith("Attribute") ? pv : pv + "Attribute")) rep.Lost.Add($"{asm}\t{typeName}\t{member}\t{pv}");
                }
                continue;
            }
            if (SkipAttr.Contains(sn)) continue;
            if (!field && prefix == "" && FieldOnlyAttr.Contains(sn.Replace("Attribute", ""))) { rep.Lost.Add($"{asm}\t{typeName}\t{member}\t{sn} (on non-field)"); continue; }
            if (hasParams || r.GetBlobBytes(ca.Value).Length != 4) { rep.Lost.Add($"{asm}\t{typeName}\t{member}\t{sn}(args)"); continue; }
            res.Add("[" + prefix + full + "]");
        }
        return res;
    }

    void Line(StringBuilder sb, int ind, string s) => sb.Append(Pad(ind)).Append(s).Append('\n');

    // ---------- constants ----------
    string FormatConst(ConstantHandle ch, string targetType)
    {
        var c = r.GetConstant(ch);
        var b = r.GetBlobReader(c.Value);
        string v;
        switch (c.TypeCode)
        {
            case ConstantTypeCode.Boolean: v = b.ReadBoolean() ? "true" : "false"; break;
            case ConstantTypeCode.Char: v = "(char)" + (int)b.ReadChar(); break;
            case ConstantTypeCode.SByte: v = "(sbyte)" + b.ReadSByte(); break;
            case ConstantTypeCode.Byte: v = "(byte)" + b.ReadByte(); break;
            case ConstantTypeCode.Int16: v = "(short)" + b.ReadInt16(); break;
            case ConstantTypeCode.UInt16: v = "(ushort)" + b.ReadUInt16(); break;
            case ConstantTypeCode.Int32: { var i = b.ReadInt32(); v = i == int.MinValue ? "int.MinValue" : i.ToString(CultureInfo.InvariantCulture); break; }
            case ConstantTypeCode.UInt32: v = b.ReadUInt32().ToString(CultureInfo.InvariantCulture) + "u"; break;
            case ConstantTypeCode.Int64: { var i = b.ReadInt64(); v = i == long.MinValue ? "long.MinValue" : i.ToString(CultureInfo.InvariantCulture) + "L"; break; }
            case ConstantTypeCode.UInt64: v = b.ReadUInt64().ToString(CultureInfo.InvariantCulture) + "UL"; break;
            case ConstantTypeCode.Single:
                { var f = b.ReadSingle(); v = float.IsNaN(f) ? "float.NaN" : float.IsPositiveInfinity(f) ? "float.PositiveInfinity" : float.IsNegativeInfinity(f) ? "float.NegativeInfinity" : f.ToString("R", CultureInfo.InvariantCulture) + "f"; break; }
            case ConstantTypeCode.Double:
                { var f = b.ReadDouble(); v = double.IsNaN(f) ? "double.NaN" : double.IsPositiveInfinity(f) ? "double.PositiveInfinity" : double.IsNegativeInfinity(f) ? "double.NegativeInfinity" : f.ToString("R", CultureInfo.InvariantCulture) + "d"; break; }
            case ConstantTypeCode.String: v = CsString(b.ReadUTF16(b.RemainingBytes)); break;
            case ConstantTypeCode.NullReference: return targetType != null && IsValueLike(targetType) ? "default" : "null";
            default: v = "default"; break;
        }
        if (targetType != null && c.TypeCode != ConstantTypeCode.String && !PrimKw.Contains(targetType) && targetType != "object")
            return "(" + targetType + ")" + (v.StartsWith("-") ? "(" + v + ")" : v);
        if (targetType == "object" && c.TypeCode != ConstantTypeCode.String) return "(object)" + v;
        if (v.StartsWith("-") && targetType != null) return v;
        return v;
    }
    static readonly HashSet<string> PrimKw = new() { "bool", "byte", "sbyte", "char", "short", "ushort", "int", "uint", "long", "ulong", "float", "double", "string" };
    static bool IsValueLike(string t) => !(t == "string" || t == "object" || t.EndsWith("[]"));

    static string CsString(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var ch in s)
        {
            switch (ch)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (ch < 32 || ch == 0x7f || (ch >= 0x80 && !char.IsLetterOrDigit(ch) && !char.IsPunctuation(ch) && !char.IsSymbol(ch)) || char.IsSurrogate(ch)) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                    else sb.Append(ch);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    // ---------- generics ----------
    string GenericDecl(GenericParameterHandleCollection gps, int skip, bool allowVariance)
    {
        var list = gps.Select(h => r.GetGenericParameter(h)).Where(g => g.Index >= skip).OrderBy(g => g.Index).ToList();
        if (list.Count == 0) return "";
        return "<" + string.Join(", ", list.Select(g =>
        {
            var v = "";
            if (allowVariance)
            {
                var va = g.Attributes & GenericParameterAttributes.VarianceMask;
                if (va == GenericParameterAttributes.Covariant) v = "out ";
                else if (va == GenericParameterAttributes.Contravariant) v = "in ";
            }
            return v + K.Id(Nm(g.Name));
        })) + ">";
    }

    string WhereClauses(GenericParameterHandleCollection gps, int skip, Ctx ctx)
    {
        var sb = new StringBuilder();
        foreach (var g in gps.Select(h => r.GetGenericParameter(h)).Where(g => g.Index >= skip).OrderBy(g => g.Index))
        {
            var parts = new List<string>();
            var a = g.Attributes;
            bool isStruct = (a & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0;
            if ((a & GenericParameterAttributes.ReferenceTypeConstraint) != 0) parts.Add("class");
            else if (isStruct) parts.Add("struct");
            foreach (var ch in g.GetConstraints())
            {
                var c = r.GetGenericParameterConstraint(ch);
                var tn = prov.Entity(c.Type, ctx);
                if (tn == "object" || tn == "global::System.ValueType") continue;
                parts.Add(tn);
            }
            if ((a & GenericParameterAttributes.DefaultConstructorConstraint) != 0 && !isStruct) parts.Add("new()");
            if (parts.Count > 0) sb.Append(" where ").Append(K.Id(Nm(g.Name))).Append(" : ").Append(string.Join(", ", parts));
        }
        return sb.ToString();
    }

    // ---------- type emission ----------
    void EmitType(StringBuilder sb, TypeDefinitionHandle th, int ind)
    {
        var t = r.GetTypeDefinition(th);
        var name = Nm(t.Name);
        var qn = prov.DefRaw(th).Replace("global::", "").Replace("`", "_");
        var declaring = t.GetDeclaringType();
        var parentCount = declaring.IsNil ? 0 : r.GetTypeDefinition(declaring).GetGenericParameters().Count;
        var ctx = TypeCtx(t);

        var attrs = t.Attributes;
        bool isIface = (attrs & TypeAttributes.Interface) != 0;
        string baseName = null;
        if (!t.BaseType.IsNil) baseName = BaseRaw(t.BaseType);
        bool isEnum = baseName == "global::System.Enum";
        bool isStruct = baseName == "global::System.ValueType";
        bool isDelegate = baseName == "global::System.MulticastDelegate";
        bool isAbstract = (attrs & TypeAttributes.Abstract) != 0, isSealed = (attrs & TypeAttributes.Sealed) != 0;

        var vis = (attrs & TypeAttributes.VisibilityMask) switch
        {
            TypeAttributes.Public or TypeAttributes.NestedPublic => "public",
            TypeAttributes.NestedFamily => "protected",
            TypeAttributes.NestedAssembly => "internal",
            TypeAttributes.NestedFamORAssem => "protected internal",
            TypeAttributes.NestedFamANDAssem => "private protected",
            TypeAttributes.NestedPrivate => "private",
            _ => "internal"
        };
        if (declaring.IsNil && vis != "public") vis = "internal";

        foreach (var a in Attrs(t.GetCustomAttributes(), qn, "")) Line(sb, ind, a);
        if ((attrs & TypeAttributes.Serializable) != 0) Line(sb, ind, "[global::System.Serializable]");
        var simple = K.Id(name.Contains('`') ? name[..name.IndexOf('`')] : name);

        var gdecl = GenericDecl(t.GetGenericParameters(), parentCount, isIface || isDelegate);
        var where = WhereClauses(t.GetGenericParameters(), parentCount, ctx);

        if (isDelegate)
        {
            MethodDefinition inv = default; bool found = false;
            foreach (var mh in t.GetMethods()) { var m = r.GetMethodDefinition(mh); if (Nm(m.Name) == "Invoke") { inv = m; found = true; } }
            var ps = found ? Params(inv, ctx, out var rt, true) : ("", "void");
            Line(sb, ind, $"{vis} delegate {(found ? ps.Item2 : "void")} {simple}{gdecl}({ps.Item1}){where};");
            return;
        }
        if (isEnum)
        {
            string under = "int";
            foreach (var fh in t.GetFields()) { var f = r.GetFieldDefinition(fh); if (Nm(f.Name) == "value__") under = f.DecodeSignature(prov, ctx); }
            var flags = Attrs(t.GetCustomAttributes(), qn, "");
            Line(sb, ind, $"{vis} enum {simple} : {under}");
            Line(sb, ind, "{");
            foreach (var fh in t.GetFields())
            {
                var f = r.GetFieldDefinition(fh);
                var fn = Nm(f.Name);
                if (fn == "value__" || (f.Attributes & FieldAttributes.Static) == 0) continue;
                var dv = f.GetDefaultValue();
                Line(sb, ind + 1, K.Id(fn) + (dv.IsNil ? "" : " = " + FormatConst(dv, null)) + ",");
            }
            Line(sb, ind, "}");
            return;
        }

        string kind = isIface ? "interface" : isStruct ? "struct" : "class";
        var mods = vis;
        if (!isIface && !isStruct)
        {
            if (isAbstract && isSealed) mods += " static";
            else if (isAbstract) mods += " abstract";
            else if (isSealed) mods += " sealed";
        }
        var bases = new List<string>();
        if (!isIface && !isStruct && baseName != null && baseName != "global::System.Object")
            bases.Add(prov.Entity(t.BaseType, ctx));
        foreach (var ih in t.GetInterfaceImplementations())
        {
            var ii = r.GetInterfaceImplementation(ih);
            bases.Add(prov.Entity(ii.Interface, ctx));
        }
        var head = $"{mods} {kind} {simple}{gdecl}" + (bases.Count > 0 ? " : " + string.Join(", ", bases) : "") + where;
        Line(sb, ind, head);
        Line(sb, ind, "{");
        EmitMembers(sb, th, t, ctx, ind + 1, isIface, isStruct, simple, qn);
        foreach (var nh in t.GetNestedTypes())
        {
            var nt = r.GetTypeDefinition(nh);
            var nn = Nm(nt.Name);
            if (K.Bad(nn.Replace("`", ""))) { rep.Skipped.Add($"{asm}\t{qn}\t{nn}\tnested compiler-generated type"); continue; }
            sb.Append('\n');
            EmitType(sb, nh, ind + 1);
        }
        Line(sb, ind, "}");
    }

    string BaseRaw(EntityHandle h)
    {
        if (h.Kind == HandleKind.TypeReference) return prov.RefRaw((TypeReferenceHandle)h);
        if (h.Kind == HandleKind.TypeDefinition) return prov.DefRaw((TypeDefinitionHandle)h);
        return "";
    }

    (string, string) Params(MethodDefinition md, Ctx ctx, out string ret, bool delegateOk = false)
    {
        var sig = md.DecodeSignature(prov, ctx);
        ret = sig.ReturnType;
        var pnames = new Dictionary<int, Parameter>();
        foreach (var ph in md.GetParameters()) { var p = r.GetParameter(ph); pnames[p.SequenceNumber] = p; }
        var parts = new List<string>();
        for (int i = 0; i < sig.ParameterTypes.Length; i++)
        {
            var ty = sig.ParameterTypes[i];
            string pn = "p" + i; string def = null; var prefix = "";
            bool isParams = false;
            if (pnames.TryGetValue(i + 1, out var p))
            {
                var n = Nm(p.Name);
                if (n.Length > 0 && !K.Bad(n)) pn = K.Id(n);
                if ((p.Attributes & ParameterAttributes.Out) != 0 && (p.Attributes & ParameterAttributes.In) == 0 && ty.StartsWith("ref ")) ty = "out " + ty[4..];
                var dh = p.GetDefaultValue();
                var bare = ty.StartsWith("ref ") || ty.StartsWith("out ") ? ty[4..] : ty;
                if (!dh.IsNil) def = FormatConst(dh, bare);
                else if ((p.Attributes & ParameterAttributes.Optional) != 0 && (p.Attributes & ParameterAttributes.HasDefault) == 0) def = "default";
                foreach (var cah in p.GetCustomAttributes())
                {
                    var ca = r.GetCustomAttribute(cah);
                    try { if (ShortAttr(AttrTypeName(ca, out _)) == "ParamArrayAttribute") isParams = true; } catch { }
                }
            }
            if (isParams && i == sig.ParameterTypes.Length - 1) prefix = "params ";
            parts.Add($"{prefix}{ty} {pn}" + (def != null && !isParams ? " = " + def : ""));
        }
        // C# requires every parameter after the first optional one to be optional (the dummy lost some defaults)
        int firstOpt = parts.FindIndex(x => x.Contains(" = "));
        if (firstOpt >= 0)
            for (int i = firstOpt + 1; i < parts.Count; i++)
                if (!parts[i].Contains(" = ") && !parts[i].StartsWith("params ")) parts[i] += " = default";
        return (string.Join(", ", parts), ret);
    }

    static readonly Dictionary<string, string> OpMap = new()
    {
        ["op_Addition"] = "+", ["op_Subtraction"] = "-", ["op_Multiply"] = "*", ["op_Division"] = "/", ["op_Modulus"] = "%",
        ["op_BitwiseAnd"] = "&", ["op_BitwiseOr"] = "|", ["op_ExclusiveOr"] = "^", ["op_LeftShift"] = "<<", ["op_RightShift"] = ">>",
        ["op_Equality"] = "==", ["op_Inequality"] = "!=", ["op_LessThan"] = "<", ["op_GreaterThan"] = ">",
        ["op_LessThanOrEqual"] = "<=", ["op_GreaterThanOrEqual"] = ">=", ["op_UnaryNegation"] = "-", ["op_UnaryPlus"] = "+",
        ["op_LogicalNot"] = "!", ["op_OnesComplement"] = "~", ["op_Increment"] = "++", ["op_Decrement"] = "--",
        ["op_True"] = "true", ["op_False"] = "false"
    };

    string MethodMods(MethodDefinition m, bool inIface, bool explicitImpl)
    {
        if (inIface || explicitImpl) return (m.Attributes & MethodAttributes.Static) != 0 && inIface ? "static " : "";
        var a = m.Attributes;
        var sb = new StringBuilder(AccessWord(Rank(a)));
        if ((a & MethodAttributes.Static) != 0) sb.Append(" static");
        else if ((a & MethodAttributes.Virtual) != 0)
        {
            if ((a & MethodAttributes.Abstract) != 0) sb.Append(" abstract");
            else if ((a & MethodAttributes.NewSlot) == 0) sb.Append((a & MethodAttributes.Final) != 0 ? " sealed override" : " override");
            else if ((a & MethodAttributes.Final) == 0) sb.Append(" virtual");
        }
        return sb.ToString();
    }

    static (string iface, string member) SplitExplicit(string name)
    {
        if (name.StartsWith(".")) return (null, name);
        // interface text may contain '.' inside generic args; the member is after the last '.' at depth 0
        int depth = 0;
        for (int i = name.Length - 1; i >= 0; i--)
        {
            var c = name[i];
            if (c == '>') depth++;
            else if (c == '<') depth--;
            else if (c == '.' && depth == 0)
            {
                var ifs = name[..i];
                var first = ifs.Split('.', '<')[0];
                var prim = new HashSet<string> { "object", "string", "int", "bool", "float", "double", "long", "short", "byte", "uint" };
                if (!prim.Contains(first)) ifs = "global::" + ifs;
                return (ifs, name[(i + 1)..]);
            }
        }
        return (null, name);
    }

    void EmitMembers(StringBuilder sb, TypeDefinitionHandle th, TypeDefinition t, Ctx tctx, int ind, bool isIface, bool isStruct, string simple, string qn)
    {
        // accessor sets
        var accessors = new HashSet<MethodDefinitionHandle>();
        foreach (var ph in t.GetProperties()) { var p = r.GetPropertyDefinition(ph); var a = p.GetAccessors(); if (!a.Getter.IsNil) accessors.Add(a.Getter); if (!a.Setter.IsNil) accessors.Add(a.Setter); }
        var eventNames = new HashSet<string>();
        foreach (var eh in t.GetEvents()) { var e = r.GetEventDefinition(eh); var a = e.GetAccessors(); if (!a.Adder.IsNil) accessors.Add(a.Adder); if (!a.Remover.IsNil) accessors.Add(a.Remover); if (!a.Raiser.IsNil) accessors.Add(a.Raiser); eventNames.Add(Nm(e.Name)); }
        var backing = new Dictionary<string, FieldDefinition>();
        foreach (var fh in t.GetFields()) { var f = r.GetFieldDefinition(fh); var n = Nm(f.Name); var m = Regex.Match(n, "^<(.+)>k__BackingField$"); if (m.Success) backing[m.Groups[1].Value] = f; }

        // fields (declaration order preserved for Unity serialisation)
        foreach (var fh in t.GetFields())
        {
            var f = r.GetFieldDefinition(fh);
            var n = Nm(f.Name);
            if (K.Bad(n)) continue;
            if ((f.Attributes & FieldAttributes.RTSpecialName) != 0) continue;
            if (eventNames.Contains(n)) continue;
            foreach (var a in Attrs(f.GetCustomAttributes(), qn, n, "", true)) Line(sb, ind, a);
            if ((f.Attributes & FieldAttributes.NotSerialized) != 0) Line(sb, ind, "[global::System.NonSerialized]");
            var ty = f.DecodeSignature(prov, tctx);
            var fa = f.Attributes;
            var acc = (fa & FieldAttributes.FieldAccessMask) switch
            {
                FieldAttributes.Public => "public", FieldAttributes.Family => "protected", FieldAttributes.Assembly => "internal",
                FieldAttributes.FamORAssem => "protected internal", FieldAttributes.FamANDAssem => "private protected", _ => "private"
            };
            if (isIface) continue;
            var sbm = new StringBuilder(acc);
            bool isConst = (fa & FieldAttributes.Literal) != 0;
            if (isConst) sbm.Append(" const");
            else
            {
                if ((fa & FieldAttributes.Static) != 0) sbm.Append(" static");
                if ((fa & FieldAttributes.InitOnly) != 0) sbm.Append(" readonly");
            }
            var line = $"{sbm} {ty} {K.Id(n)}";
            if (isConst) { var dv = f.GetDefaultValue(); line += dv.IsNil ? " = default" : " = " + FormatConst(dv, ty); }
            Line(sb, ind, line + ";");
        }

        // methods
        foreach (var mh in t.GetMethods())
        {
            var m = r.GetMethodDefinition(mh);
            var n = Nm(m.Name);
            if (accessors.Contains(mh)) continue;
            if (n == ".cctor") continue;
            if (K.Bad(n.Replace(".ctor", "ctor"))) continue;
            var mctx = new Ctx { TP = tctx.TP, MP = m.GetGenericParameters().Select(h => r.GetGenericParameter(h)).OrderBy(g => g.Index).Select(g => K.Id(Nm(g.Name))).ToArray() };
            foreach (var a in Attrs(m.GetCustomAttributes(), qn, n)) Line(sb, ind, a);
            var (ps, ret) = Params(m, mctx, out _);
            bool isAbs = (m.Attributes & MethodAttributes.Abstract) != 0;
            string body = isIface || isAbs ? ";" : " { throw null; }";
            if (n == ".ctor")
            {
                if ((m.Attributes & MethodAttributes.Static) != 0) continue;
                Line(sb, ind, $"{AccessWord(Rank(m.Attributes))} {simple}({ps}){BaseInit(t, th, tctx, m)} {{ throw null; }}");
                continue;
            }
            if (n == "Finalize" && !isIface) { Line(sb, ind, $"~{simple}() {{ }}"); continue; }
            var (ifs, member) = SplitExplicit(n);
            bool expl = ifs != null && !isIface;
            if (expl && (m.Attributes & MethodAttributes.Static) == 0 && member.StartsWith("get_") || false) { }
            if (OpMap.TryGetValue(n, out var op) && (m.Attributes & MethodAttributes.Static) != 0 && !isIface)
            {
                Line(sb, ind, $"{AccessWord(Rank(m.Attributes))} static {ret} operator {op}({ps}) {{ throw null; }}");
                continue;
            }
            if ((n == "op_Implicit" || n == "op_Explicit") && !isIface)
            {
                Line(sb, ind, $"{AccessWord(Rank(m.Attributes))} static {(n == "op_Implicit" ? "implicit" : "explicit")} operator {ret}({ps}) {{ throw null; }}");
                continue;
            }
            var mods = MethodMods(m, isIface, expl);
            var gd = GenericDecl(m.GetGenericParameters(), 0, false);
            var wh = (expl || (m.Attributes & (MethodAttributes.Virtual | MethodAttributes.NewSlot)) == MethodAttributes.Virtual && !isIface && !isAbs) ? "" : WhereClauses(m.GetGenericParameters(), 0, mctx);
            if (expl) Line(sb, ind, $"{ret} {ifs}.{K.Id(member)}{gd}({ps}){wh}{body}");
            else Line(sb, ind, $"{mods}{(mods.Length > 0 ? " " : "")}{ret} {K.Id(n)}{gd}({ps}){wh}{body}");
        }

        // properties
        foreach (var ph in t.GetProperties())
        {
            var p = r.GetPropertyDefinition(ph);
            var n = Nm(p.Name);
            if (K.Bad(n)) continue;
            var acc = p.GetAccessors();
            var gm = acc.Getter.IsNil ? default : r.GetMethodDefinition(acc.Getter);
            var sm = acc.Setter.IsNil ? default : r.GetMethodDefinition(acc.Setter);
            if (acc.Getter.IsNil && acc.Setter.IsNil) continue;
            var main = acc.Getter.IsNil ? sm : (acc.Setter.IsNil ? gm : (Rank(gm.Attributes) >= Rank(sm.Attributes) ? gm : sm));
            var psig = p.DecodeSignature(prov, tctx);
            var (ifs, member) = SplitExplicit(n);
            bool expl = ifs != null && !isIface;
            bool indexer = psig.ParameterTypes.Length > 0;
            string idxParams = "";
            if (indexer)
            {
                var src = acc.Getter.IsNil ? sm : gm;
                var all = Params(src, tctx, out _).Item1;
                if (acc.Getter.IsNil)
                {
                    // setter has trailing value param; drop it
                    var lst = SplitTop(all); lst.RemoveAt(lst.Count - 1); all = string.Join(", ", lst);
                }
                idxParams = all;
            }
            var mods = MethodMods(main, isIface, expl);
            int pr = Rank(main.Attributes);
            string ga = "", sa = "";
            if (!isIface && !expl)
            {
                if (!acc.Getter.IsNil && Rank(gm.Attributes) < pr) ga = AccessWord(Rank(gm.Attributes)) + " ";
                if (!acc.Setter.IsNil && Rank(sm.Attributes) < pr) sa = AccessWord(Rank(sm.Attributes)) + " ";
            }
            var nameStr = indexer ? (expl ? $"{ifs}.this[{idxParams}]" : $"this[{idxParams}]") : (expl ? $"{ifs}.{K.Id(member)}" : K.Id(n));
            if (indexer && expl) nameStr = $"{ifs}.this[{idxParams}]";
            bool isAbs = (main.Attributes & MethodAttributes.Abstract) != 0;
            bool overrides = (main.Attributes & MethodAttributes.Virtual) != 0 && (main.Attributes & MethodAttributes.NewSlot) == 0;
            // auto-property
            foreach (var a in Attrs(p.GetCustomAttributes(), qn, n, "", true)) Line(sb, ind, a);
            string accBody;
            if (isIface || isAbs)
                accBody = (acc.Getter.IsNil ? "" : ga + "get; ") + (acc.Setter.IsNil ? "" : sa + "set; ");
            else if (!expl && !overrides && !indexer && backing.TryGetValue(n, out var bf) && !(isStruct && false))
            {
                accBody = (acc.Getter.IsNil ? "" : ga + "get; ") + (acc.Setter.IsNil ? "" : sa + "set; ");
                foreach (var a in Attrs(bf.GetCustomAttributes(), qn, n, "field: ", true)) Line(sb, ind, a);
            }
            else
                accBody = (acc.Getter.IsNil ? "" : ga + "get { throw null; } ") + (acc.Setter.IsNil ? "" : sa + "set { throw null; } ");
            Line(sb, ind, $"{mods}{(mods.Length > 0 ? " " : "")}{psig.ReturnType} {nameStr} {{ {accBody}}}".Replace("  ", " "));
        }

        // events
        foreach (var eh in t.GetEvents())
        {
            var e = r.GetEventDefinition(eh);
            var n = Nm(e.Name);
            if (K.Bad(n)) continue;
            var acc = e.GetAccessors();
            var am = acc.Adder.IsNil ? (acc.Remover.IsNil ? default : r.GetMethodDefinition(acc.Remover)) : r.GetMethodDefinition(acc.Adder);
            if (acc.Adder.IsNil && acc.Remover.IsNil) continue;
            var ty = prov.Entity(e.Type, tctx);
            var (ifs, member) = SplitExplicit(n);
            bool expl = ifs != null && !isIface;
            var mods = MethodMods(am, isIface, expl);
            bool isAbs = (am.Attributes & MethodAttributes.Abstract) != 0;
            bool virt = (am.Attributes & MethodAttributes.Virtual) != 0;
            foreach (var a in Attrs(e.GetCustomAttributes(), qn, n)) Line(sb, ind, a);
            var pre = mods + (mods.Length > 0 ? " " : "");
            if (isIface || isAbs) Line(sb, ind, $"{pre}event {ty} {K.Id(n)};");
            else if (expl) Line(sb, ind, $"event {ty} {ifs}.{K.Id(member)} {{ add {{ throw null; }} remove {{ throw null; }} }}");
            else if (virt && (am.Attributes & MethodAttributes.NewSlot) == 0)
                Line(sb, ind, $"{pre}event {ty} {K.Id(n)} {{ add {{ throw null; }} remove {{ throw null; }} }}");
            else Line(sb, ind, $"{pre}event {ty} {K.Id(n)};");
        }
    }

    static List<string> SplitTop(string s)
    {
        var res = new List<string>(); int depth = 0, st = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '<' || s[i] == '[' || s[i] == '(') depth++;
            else if (s[i] == '>' || s[i] == ']' || s[i] == ')') depth--;
            else if (s[i] == ',' && depth == 0) { res.Add(s[st..i].Trim()); st = i + 1; }
        }
        if (s.Length > 0) res.Add(s[st..].Trim());
        return res;
    }

    string BaseInit(TypeDefinition t, TypeDefinitionHandle th, Ctx ctx, MethodDefinition ctor)
    {
        if (t.BaseType.IsNil) return "";
        var braw = BaseRaw(t.BaseType);
        string baseArgsText = null;
        EntityHandle bh = t.BaseType;
        if (bh.Kind == HandleKind.TypeSpecification)
        {
            var spec = r.GetTypeSpecification((TypeSpecificationHandle)bh);
            var br = r.GetBlobReader(spec.Signature);
            if (br.ReadByte() != 0x15) return "";
            br.ReadByte();
            var inner = br.ReadTypeHandle();
            var full = prov.Entity(bh, ctx);
            braw = inner.Kind == HandleKind.TypeReference ? prov.RefRaw((TypeReferenceHandle)inner) : prov.DefRaw((TypeDefinitionHandle)inner);
            int lt = full.LastIndexOf('<');
            baseArgsText = lt >= 0 ? full[(lt + 1)..^1] : null;
        }
        if (braw == "object" || braw == "global::System.ValueType" || braw == "global::System.Object") return "";
        var e = TypeIndex.Find(braw);
        if (e == null) { rep.Skipped.Add($"{asm}\t{braw}\t\tbase type not found for ctor lookup"); return ""; }
        var bt = e.R.GetTypeDefinition(e.H);
        var bctx = new Ctx();
        if (baseArgsText != null)
        {
            var args = SplitTop(baseArgsText);
            int n = bt.GetGenericParameters().Count;
            bctx.TP = args.Skip(Math.Max(0, args.Count - n)).ToArray();
        }
        var bprov = new Prov(e.R);
        bool sameAsm = e.Asm == asm;
        var cands = new List<(int, MethodDefinition)>();
        foreach (var mh in bt.GetMethods())
        {
            var m = e.R.GetMethodDefinition(mh);
            if (e.R.GetString(m.Name) != ".ctor") continue;
            var rank = Rank(m.Attributes);
            bool acc = rank >= 3 || (rank == 2 && sameAsm) || (rank == 4);
            if (!acc) continue;
            var sig = m.DecodeSignature(bprov, bctx);
            cands.Add((sig.ParameterTypes.Length, m));
        }
        if (cands.Count == 0 || cands.Any(c => c.Item1 == 0)) return "";
        var best = cands.OrderBy(c => c.Item1).First().Item2;
        var bs = best.DecodeSignature(bprov, bctx);
        var pargs = bs.ParameterTypes.Select(p => p.StartsWith("ref ") ? "default" : $"default({p})");
        return " : base(" + string.Join(", ", pargs) + ")";
    }
}

// Fidelity check: compare dummy assembly (A) against compiled skeleton (B).
static class Diff
{
    static string Full(MetadataReader r, TypeDefinitionHandle h)
    {
        var t = r.GetTypeDefinition(h);
        var d = t.GetDeclaringType();
        var n = r.GetString(t.Name);
        return d.IsNil ? (r.GetString(t.Namespace) is { Length: > 0 } ns ? ns + "." : "") + n : Full(r, d) + "/" + n;
    }
    static bool Gen(string s) => s.Contains('<') || s.Contains('>');
    public static int Run(string a, string b)
    {
        var ra = new PEReader(File.OpenRead(a)).GetMetadataReader();
        var rb = new PEReader(File.OpenRead(b)).GetMetadataReader();
        var tb = rb.TypeDefinitions.ToDictionary(h => Full(rb, h));
        int missT = 0, missM = 0, missF = 0, orderBad = 0, missP = 0, missE = 0, checkedT = 0, flagBad = 0;
        var samples = new List<string>();
        void S(string x) { if (samples.Count < 40) samples.Add(x); }
        foreach (var h in ra.TypeDefinitions)
        {
            var name = Full(ra, h);
            if (name == "<Module>" || Gen(name)) continue;
            checkedT++;
            if (!tb.TryGetValue(name, out var hb)) { missT++; S("type " + name); continue; }
            var ta = ra.GetTypeDefinition(h); var tbb = rb.GetTypeDefinition(hb);
            if ((ta.Attributes & (TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.Interface | TypeAttributes.VisibilityMask | TypeAttributes.Serializable)) != (tbb.Attributes & (TypeAttributes.Abstract | TypeAttributes.Sealed | TypeAttributes.Interface | TypeAttributes.VisibilityMask | TypeAttributes.Serializable))) { flagBad++; S("flags " + name); }
            var fa = ta.GetFields().Select(x => ra.GetString(ra.GetFieldDefinition(x).Name)).Where(n => !Gen(n)).ToList();
            var fb = tbb.GetFields().Select(x => rb.GetString(rb.GetFieldDefinition(x).Name)).ToList();
            var evn = ta.GetEvents().Select(x => ra.GetString(ra.GetEventDefinition(x).Name)).ToHashSet();
            var fa2 = fa.Where(n => !evn.Contains(n) && n != "value__" || n == "value__").ToList();
            var fb2 = fb.Where(n => !evn.Contains(n)).ToList();
            var propBack = ta.GetFields().Select(x => ra.GetString(ra.GetFieldDefinition(x).Name)).Where(n => Gen(n) && n.EndsWith("k__BackingField")).ToList();
            foreach (var n in fa2) if (!fb.Contains(n)) { missF++; S($"field {name}::{n}"); }
            var common = fa2.Where(fb.Contains).ToList();
            var commonB = fb.Where(fa2.Contains).ToList();
            if (!common.SequenceEqual(commonB)) { orderBad++; S("field order " + name); }
            var ma = ta.GetMethods().Select(x => ra.GetMethodDefinition(x)).Where(m => !Gen(ra.GetString(m.Name)) && ra.GetString(m.Name) != ".cctor").Select(m => ra.GetString(m.Name) + "/" + m.GetParameters().Count).ToList();
            var mb = tbb.GetMethods().Select(x => rb.GetMethodDefinition(x)).Select(m => rb.GetString(m.Name) + "/" + m.GetParameters().Count).ToHashSet();
            var mbn = mb.Select(x => x.Split('/')[0]).ToHashSet();
            foreach (var m in ma)
            {
                var nm = m.Split('/')[0];
                if (nm == "Finalize") continue;
                // explicit impls and operators get re-emitted under C# names; compare loosely by dropping those
                if (!mb.Contains(m) && !(nm.Contains('.') && nm != ".ctor") ) { missM++; S($"method {name}::{m}"); }
            }
            var pa = ta.GetProperties().Select(x => ra.GetString(ra.GetPropertyDefinition(x).Name)).ToList();
            var pb = tbb.GetProperties().Select(x => rb.GetString(rb.GetPropertyDefinition(x).Name)).ToHashSet();
            foreach (var p in pa) if (!pb.Contains(p) && !p.Contains('<') && !p.Contains('.')) { missP++; S($"prop {name}::{p}"); }
            var ea = ta.GetEvents().Select(x => ra.GetString(ra.GetEventDefinition(x).Name)).ToList();
            var eb = tbb.GetEvents().Select(x => rb.GetString(rb.GetEventDefinition(x).Name)).ToHashSet();
            foreach (var e in ea) if (!eb.Contains(e) && !e.Contains('<') && !e.Contains('.')) { missE++; S($"event {name}::{e}"); }
        }
        Console.WriteLine($"diff {Path.GetFileName(a)}: types checked {checkedT}, missing types {missT}, type flag diffs {flagBad}, missing fields {missF}, field order diffs {orderBad}, missing methods {missM}, missing props {missP}, missing events {missE}");
        foreach (var x in samples) Console.WriteLine("  " + x);
        return 0;
    }
}
