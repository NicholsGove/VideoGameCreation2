// A small JSON reader and writer. Content and saves are plain JSON, and the
// core cannot use an engine or framework serializer, so it carries its own.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Farrowgate
{
    /// A JSON object with typed getters that fall back to a default.
    public sealed class JObj : Dictionary<string, object>
    {
        public bool Has(string k) => ContainsKey(k);
        public string Str(string k, string def = "")
        {
            return TryGetValue(k, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : def;
        }
        public double Num(string k, double def = 0)
        {
            if (!TryGetValue(k, out var v) || v == null) return def;
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is long l) return l;
            if (v is float f) return f;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)) return p;
            return def;
        }
        public int Int(string k, int def = 0) => (int)Math.Round(Num(k, def));
        public float Float(string k, float def = 0) => (float)Num(k, def);
        public bool Bool(string k, bool def = false)
        {
            if (!TryGetValue(k, out var v) || v == null) return def;
            if (v is bool b) return b;
            if (v is double d) return d != 0;
            return def;
        }
        public JObj Obj(string k) => TryGetValue(k, out var v) ? v as JObj : null;
        public JArr Arr(string k) => TryGetValue(k, out var v) ? v as JArr : null;
        /// The object under a key, created empty if it is missing.
        public JObj ObjOrNew(string k)
        {
            var o = Obj(k);
            if (o == null) { o = new JObj(); this[k] = o; }
            return o;
        }
        public JArr ArrOrNew(string k)
        {
            var a = Arr(k);
            if (a == null) { a = new JArr(); this[k] = a; }
            return a;
        }
    }

    public sealed class JArr : List<object>
    {
        public JObj Obj(int i) => this[i] as JObj;
        public JArr Arr(int i) => this[i] as JArr;
        public string Str(int i) => Convert.ToString(this[i], CultureInfo.InvariantCulture);
        public double Num(int i)
        {
            var v = this[i];
            if (v is double d) return d;
            if (v is int n) return n;
            if (v is long l) return l;
            if (v is float f) return f;
            return 0;
        }
        public int Int(int i) => (int)Math.Round(Num(i));
        public float Float(int i) => (float)Num(i);
    }

    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            var v = ReadValue(text, ref i);
            return v;
        }

        public static JObj ParseObj(string text)
        {
            return Parse(text) as JObj ?? new JObj();
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\n' || s[i] == '\r' || s[i] == '\t' || s[i] == '﻿')) i++;
        }

        static object ReadValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) throw new FormatException("Unexpected end of JSON");
            char c = s[i];
            if (c == '{')
            {
                var o = new JObj();
                i++;
                SkipWs(s, ref i);
                if (s[i] == '}') { i++; return o; }
                while (true)
                {
                    SkipWs(s, ref i);
                    string key = ReadString(s, ref i);
                    SkipWs(s, ref i);
                    if (s[i] != ':') throw new FormatException("Expected ':' at " + i);
                    i++;
                    o[key] = ReadValue(s, ref i);
                    SkipWs(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return o; }
                    throw new FormatException("Expected ',' or '}' at " + i);
                }
            }
            if (c == '[')
            {
                var a = new JArr();
                i++;
                SkipWs(s, ref i);
                if (s[i] == ']') { i++; return a; }
                while (true)
                {
                    a.Add(ReadValue(s, ref i));
                    SkipWs(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return a; }
                    throw new FormatException("Expected ',' or ']' at " + i);
                }
            }
            if (c == '"') return ReadString(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int start = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
            if (i == start) throw new FormatException("Unexpected character '" + c + "' at " + i);
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static string ReadString(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("Expected string at " + i);
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\')
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                            i += 4;
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            throw new FormatException("Unterminated string");
        }

        public static string Write(object v, bool pretty = true)
        {
            var sb = new StringBuilder();
            WriteValue(sb, v, pretty, 0);
            return sb.ToString();
        }

        static void Indent(StringBuilder sb, bool pretty, int depth)
        {
            if (!pretty) return;
            sb.Append('\n');
            for (int i = 0; i < depth; i++) sb.Append('\t');
        }

        static void WriteValue(StringBuilder sb, object v, bool pretty, int depth)
        {
            switch (v)
            {
                case null: sb.Append("null"); break;
                case bool b: sb.Append(b ? "true" : "false"); break;
                case string s: WriteString(sb, s); break;
                case int i: sb.Append(i.ToString(CultureInfo.InvariantCulture)); break;
                case long l: sb.Append(l.ToString(CultureInfo.InvariantCulture)); break;
                case float f: sb.Append(((double)f).ToString("R", CultureInfo.InvariantCulture)); break;
                case double d:
                    if (d == Math.Floor(d) && Math.Abs(d) < 1e15) sb.Append(((long)d).ToString(CultureInfo.InvariantCulture));
                    else sb.Append(d.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case JObj o:
                    if (o.Count == 0) { sb.Append("{}"); break; }
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in o)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Indent(sb, pretty, depth + 1);
                        WriteString(sb, kv.Key);
                        sb.Append(pretty ? ": " : ":");
                        WriteValue(sb, kv.Value, pretty, depth + 1);
                    }
                    Indent(sb, pretty, depth);
                    sb.Append('}');
                    break;
                case JArr a:
                    if (a.Count == 0) { sb.Append("[]"); break; }
                    sb.Append('[');
                    for (int k = 0; k < a.Count; k++)
                    {
                        if (k > 0) sb.Append(',');
                        Indent(sb, pretty, depth + 1);
                        WriteValue(sb, a[k], pretty, depth + 1);
                    }
                    Indent(sb, pretty, depth);
                    sb.Append(']');
                    break;
                default:
                    WriteString(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
                    break;
            }
        }

        static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        /// A deep copy of a JSON tree.
        public static object Clone(object v)
        {
            if (v is JObj o)
            {
                var n = new JObj();
                foreach (var kv in o) n[kv.Key] = Clone(kv.Value);
                return n;
            }
            if (v is JArr a)
            {
                var n = new JArr();
                foreach (var e in a) n.Add(Clone(e));
                return n;
            }
            return v;
        }
    }

    /// How the core reads its files. Unity serves them from Resources; the
    /// test host reads them from disk.
    public interface IFiles
    {
        /// A text file under the content root, e.g. "data/items.json".
        string Text(string path);
        /// A binary file under the content root, e.g. "art/world/props.png".
        byte[] Bytes(string path);
        bool Exists(string path);
    }
}
