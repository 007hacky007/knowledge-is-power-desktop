// Port's own JSON writer under the name the game calls (telemetry events); compact output, ASCII only.
using System;
using System.Collections;
using System.Globalization;
using System.Text;

namespace MiniJSON
{
    public static class Json
    {
        public static string Serialize(object obj)
        {
            var text = new StringBuilder();
            Write(text, obj);
            return text.ToString();
        }

        static void Write(StringBuilder text, object value)
        {
            switch (value)
            {
                case null: text.Append("null"); break;
                case bool b: text.Append(b ? "true" : "false"); break;
                case string s: WriteString(text, s); break;
                case IDictionary map: WriteMap(text, map); break;
                case IEnumerable list: WriteList(text, list); break;
                case float f: text.Append(f.ToString("R", CultureInfo.InvariantCulture)); break;
                case double d: text.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
                case sbyte _: case byte _: case short _: case ushort _: case int _: case uint _: case long _: case ulong _: case decimal _:
                    text.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
                    break;
                default: WriteString(text, value.ToString()); break;
            }
        }

        static void WriteMap(StringBuilder text, IDictionary map)
        {
            text.Append('{');
            bool first = true;
            foreach (DictionaryEntry entry in map)
            {
                if (!first)
                    text.Append(',');
                first = false;
                WriteString(text, entry.Key.ToString());
                text.Append(':');
                Write(text, entry.Value);
            }
            text.Append('}');
        }

        static void WriteList(StringBuilder text, IEnumerable list)
        {
            text.Append('[');
            bool first = true;
            foreach (object item in list)
            {
                if (!first)
                    text.Append(',');
                first = false;
                Write(text, item);
            }
            text.Append(']');
        }

        static void WriteString(StringBuilder text, string value)
        {
            text.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\b': text.Append("\\b"); break;
                    case '\f': text.Append("\\f"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    default:
                        if (c >= ' ' && c <= '~')
                            text.Append(c);
                        else
                            text.Append("\\u").Append(((int)c).ToString("x4"));
                        break;
                }
            }
            text.Append('"');
        }
    }
}
