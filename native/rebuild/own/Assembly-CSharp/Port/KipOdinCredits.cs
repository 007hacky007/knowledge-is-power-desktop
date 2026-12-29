// KIP-COMPAT: minimal reader for the Odin binary format (SerializedFormat 0) that holds CreditsData.Credits.
// The Odin runtime is a paid asset and is not part of the port; the shipped en_Credits.credits.asset and the other locales
// only use: reference nodes, struct nodes, arrays, strings, int, float and external-reference-by-index entries (verified
// by parsing every locale file: 478 lines in en_Credits). Anything else aborts the read and leaves the list empty.
using System;
using System.Collections.Generic;
using System.Text;

namespace KipPort
{
    public static class KipOdinCredits
    {
        sealed class R
        {
            public byte[] b; public int p;
            public Dictionary<int, string> types = new Dictionary<int, string>();
            public byte Byte() { return b[p++]; }
            public int I32() { int v = BitConverter.ToInt32(b, p); p += 4; return v; }
            public long I64() { long v = BitConverter.ToInt64(b, p); p += 8; return v; }
            public float F32() { float v = BitConverter.ToSingle(b, p); p += 4; return v; }
            public string Str()
            {
                bool wide = Byte() != 0; int n = I32();
                string s = wide ? Encoding.Unicode.GetString(b, p, n * 2) : Encoding.ASCII.GetString(b, p, n);
                p += wide ? n * 2 : n;
                return s;
            }
            public string Type()
            {
                byte e = Byte();
                if (e == 0x2f) { int id = I32(); string n = Str(); types[id] = n; return n; }
                if (e == 0x30) return types[I32()];
                if (e == 0x2e) return null;
                throw new Exception("odin: type entry " + e);
            }
        }

        sealed class Node
        {
            public string type; public bool isArray;
            public List<KeyValuePair<string, object>> fields = new List<KeyValuePair<string, object>>();
            public List<object> items = new List<object>();
            public object Get(string n) { foreach (var kv in fields) if (kv.Key == n) return kv.Value; return null; }
        }

        sealed class ExtRef { public int index; }

        static bool ReadEntry(R r, out string name, out object value)
        {
            name = null; value = null;
            byte e = r.Byte();
            if (e == 5 || e == 7 || e == 49) return false; // EndOfNode, EndOfArray, EndOfStream
            bool named = e == 1 || e == 3 || e == 9 || e == 11 || e == 13 || e == 50 || (e >= 15 && e <= 45 && (e & 1) == 1);
            if (named) name = r.Str();
            switch (e)
            {
                case 1: case 2:
                {
                    var n = new Node { type = r.Type() }; r.I32();
                    ReadChildren(r, n); value = n; return true;
                }
                case 3: case 4:
                {
                    var n = new Node { type = r.Type() };
                    ReadChildren(r, n); value = n; return true;
                }
                case 6:
                {
                    var n = new Node { isArray = true }; r.I64();
                    string cn; object cv;
                    while (ReadEntry(r, out cn, out cv)) n.items.Add(cv);
                    value = n; return true;
                }
                case 11: case 12: value = new ExtRef { index = r.I32() }; return true;
                case 23: case 24: value = r.I32(); return true;
                case 31: case 32: value = r.F32(); return true;
                case 39: case 40: value = r.Str(); return true;
                case 45: case 46: value = null; return true;
                default: throw new Exception("odin: entry " + e + " at " + r.p);
            }
        }

        static void ReadChildren(R r, Node n)
        {
            string name; object v;
            while (ReadEntry(r, out name, out v)) n.fields.Add(new KeyValuePair<string, object>(name, v));
        }

        static string S(Node n, string f) { return n.Get(f) as string; }

        static ICreditsLine Make(Node n, List<UnityEngine.Object> refs)
        {
            string t = n.type == null ? "" : n.type;
            int c = t.IndexOf(',');
            if (c >= 0) t = t.Substring(0, c);
            switch (t)
            {
                case "TitleCreditsLine": return new TitleCreditsLine { Title = S(n, "Title") };
                case "SpaceCreditsLine": { object o = n.Get("Space"); return new SpaceCreditsLine { Space = o is int ? (int)o : 0 }; }
                case "SingleColumnCreditsLine": return new SingleColumnCreditsLine { Text = S(n, "Text") };
                case "SingleColumnSmallCreditsLine": return new SingleColumnSmallCreditsLine { Text = S(n, "Text") };
                case "TwoColumnsCreditsLine": return new TwoColumnsCreditsLine { Header = S(n, "Header"), Text = S(n, "Text") };
                case "ImageCreditsLine":
                {
                    var l = new ImageCreditsLine();
                    var er = n.Get("Sprite") as ExtRef;
                    if (er != null && refs != null && er.index >= 0 && er.index < refs.Count) l.Sprite = refs[er.index] as UnityEngine.Sprite;
                    object w = n.Get("Width"), h = n.Get("Height");
                    l.Width = w is float ? (float)w : 0f; l.Height = h is float ? (float)h : 0f;
                    return l;
                }
            }
            return null;
        }

        // Returns the Credits list, or null when the data is empty or not in the supported subset.
        public static List<ICreditsLine> ReadCredits(byte[] bytes, List<UnityEngine.Object> refs)
        {
            if (bytes == null || bytes.Length < 8) return null;
            try
            {
                var r = new R { b = bytes };
                string name; object v;
                while (ReadEntry(r, out name, out v))
                {
                    if (name != "Credits") continue;
                    var list = v as Node;
                    if (list == null || list.fields.Count == 0) return null;
                    var arr = list.fields[0].Value as Node;
                    if (arr == null) return null;
                    var res = new List<ICreditsLine>(arr.items.Count);
                    foreach (object o in arr.items)
                    {
                        var ln = o as Node; if (ln == null) continue;
                        ICreditsLine l = Make(ln, refs);
                        if (l != null) res.Add(l);
                    }
                    return res;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("KipOdinCredits: " + ex.Message);
            }
            return null;
        }
    }
}
