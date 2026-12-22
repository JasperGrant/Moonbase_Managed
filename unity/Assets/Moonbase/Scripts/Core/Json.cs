using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Moonbase
{
    /// <summary>A small JSON reader: a value that can be asked for a key, an index or a number. Anything missing is Null, never an exception.</summary>
    public sealed class J
    {
        static readonly List<J> NoItems = new List<J>();
        static readonly Dictionary<string, J> NoKeys = new Dictionary<string, J>();
        public static readonly J Null = new J();

        List<J> list; Dictionary<string, J> map; string str; double num; char kind = 'n'; // n null, b bool, d number, s string, a array, o object

        public bool IsNull => kind == 'n';
        public bool Bool => kind == 'b' ? num != 0 : kind == 'd' ? num != 0 : kind != 'n'; // truthy, as the web pages read it
        public double Num => kind == 'd' || kind == 'b' ? num : 0;
        public float F => (float)Num;
        public int Int => (int)Math.Round(Num);
        public string Str => kind == 's' ? str : null;
        public IReadOnlyList<J> Items => list ?? NoItems;
        public IReadOnlyDictionary<string, J> Keys => map ?? NoKeys;
        public J this[string key] => map != null && map.TryGetValue(key, out var v) ? v : Null;
        public J this[int i] => list != null && i >= 0 && i < list.Count ? list[i] : Null;
        public float Or(float fallback) => IsNull ? fallback : F;

        public static J Parse(string text) { int i = 0; var v = Value(text, ref i); return v; }

        static void Space(string s, ref int i) { while (i < s.Length && s[i] <= ' ') i++; }

        static J Value(string s, ref int i)
        {
            Space(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON ends early");
            char c = s[i];
            if (c == '{')
            {
                var o = new J { kind = 'o', map = new Dictionary<string, J>() };
                for (i++; ;)
                {
                    Space(s, ref i);
                    if (s[i] == '}') { i++; return o; }
                    if (s[i] == ',') { i++; continue; }
                    string k = Text(s, ref i); Space(s, ref i);
                    if (s[i] != ':') throw new FormatException("JSON: no colon at " + i);
                    i++; o.map[k] = Value(s, ref i);
                }
            }
            if (c == '[')
            {
                var a = new J { kind = 'a', list = new List<J>() };
                for (i++; ;)
                {
                    Space(s, ref i);
                    if (s[i] == ']') { i++; return a; }
                    if (s[i] == ',') { i++; continue; }
                    a.list.Add(Value(s, ref i));
                }
            }
            if (c == '"') return new J { kind = 's', str = Text(s, ref i) };
            if (c == 't') { i += 4; return new J { kind = 'b', num = 1 }; }
            if (c == 'f') { i += 5; return new J { kind = 'b' }; }
            if (c == 'n') { i += 4; return Null; }
            int from = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
            if (i == from) throw new FormatException("JSON: unexpected '" + c + "' at " + i);
            return new J { kind = 'd', num = double.Parse(s.Substring(from, i - from), NumberStyles.Float, CultureInfo.InvariantCulture) };
        }

        static string Text(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("JSON: no quote at " + i);
            int from = ++i;
            while (s[i] != '"' && s[i] != '\\') i++;
            if (s[i] == '"') return s.Substring(from, i++ - from);
            var b = new StringBuilder(s, from, i - from, 64);
            for (; s[i] != '"'; i++)
            {
                if (s[i] != '\\') { b.Append(s[i]); continue; }
                char e = s[++i];
                if (e == 'u') { b.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; }
                else b.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'r' ? '\r' : e == 'b' ? '\b' : e == 'f' ? '\f' : e);
            }
            i++; return b.ToString();
        }
    }

    /// <summary>Writes the small messages this game sends: Msg.Of("t", "ptt", "on", true).</summary>
    public static class Msg
    {
        public static string Of(params object[] pairs)
        {
            var b = new StringBuilder("{");
            for (int i = 0; i < pairs.Length; i += 2) { if (i > 0) b.Append(','); Write(b, pairs[i]); b.Append(':'); Write(b, pairs[i + 1]); }
            return b.Append('}').ToString();
        }
        /// <summary>An action for the game: {"t":"do","a":{...}}</summary>
        public static string Do(params object[] pairs) => "{\"t\":\"do\",\"a\":" + Of(pairs) + "}";

        static void Write(StringBuilder b, object v)
        {
            switch (v)
            {
                case null: b.Append("null"); break;
                case bool t: b.Append(t ? "true" : "false"); break;
                case string s:
                    b.Append('"'); foreach (char c in s) { if (c == '"' || c == '\\') b.Append('\\'); if (c >= ' ') b.Append(c); } b.Append('"'); break;
                case int n: b.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case float f: b.Append(float.IsNaN(f) || float.IsInfinity(f) ? "0" : Math.Round((double)f, 3).ToString("0.###", CultureInfo.InvariantCulture)); break;
                case double d: b.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : Math.Round(d, 3).ToString("0.###", CultureInfo.InvariantCulture)); break;
                case float[] list: b.Append('['); for (int i = 0; i < list.Length; i++) { if (i > 0) b.Append(','); Write(b, list[i]); } b.Append(']'); break;
                case float[][] lists: b.Append('['); for (int i = 0; i < lists.Length; i++) { if (i > 0) b.Append(','); Write(b, lists[i]); } b.Append(']'); break;
                default: throw new ArgumentException("cannot send a " + v.GetType());
            }
        }
    }
}
