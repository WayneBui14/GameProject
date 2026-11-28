// Data/Parsers/SimpleJson.cs
// Pure C# zero-dependency JSON parser & serializer.
// Hoạt động đồng nhất trên Unity (mọi phiên bản) và .NET Console/Test mà không cần NuGet ngoài.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CardGame.Data.Parsers
{
    /// <summary>
    /// Lightweight recursive-descent JSON reader & writer.
    /// Objects -> Dictionary&lt;string, object&gt;, Arrays -> List&lt;object&gt;, Numbers -> double/long.
    /// </summary>
    public static class SimpleJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new FormatException("JSON input is empty.");

            var parser = new Parser(json);
            return parser.ParseValue();
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            if (Parse(json) is Dictionary<string, object> dict)
                return dict;
            throw new FormatException("Expected root JSON object.");
        }

        public static string Stringify(object value, bool pretty = false)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, pretty, 0);
            return sb.ToString();
        }

        // ── Typed Dictionary Helpers ───────────────────────────────────────

        public static string GetString(Dictionary<string, object> d, string key, string fallback = null)
            => d != null && d.TryGetValue(key, out var v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : fallback;

        public static int GetInt(Dictionary<string, object> d, string key, int fallback = 0)
            => d != null && d.TryGetValue(key, out var v) && v != null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : fallback;

        public static double GetDouble(Dictionary<string, object> d, string key, double fallback = 0.0)
            => d != null && d.TryGetValue(key, out var v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : fallback;

        public static bool GetBool(Dictionary<string, object> d, string key, bool fallback = false)
            => d != null && d.TryGetValue(key, out var v) && v != null ? Convert.ToBoolean(v, CultureInfo.InvariantCulture) : fallback;

        public static Dictionary<string, object> GetObject(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;

        public static List<object> GetList(Dictionary<string, object> d, string key)
            => d != null && d.TryGetValue(key, out var v) ? v as List<object> : null;

        // ── Parser ─────────────────────────────────────────────────────────

        private sealed class Parser
        {
            private readonly string _src;
            private int _pos;

            public Parser(string src) => _src = src;

            public object ParseValue()
            {
                SkipWhitespace();
                if (_pos >= _src.Length) throw new FormatException("Unexpected end of JSON.");

                char c = _src[_pos];
                return c switch
                {
                    '{' => ParseObject(),
                    '[' => ParseArray(),
                    '"' => ParseString(),
                    't' or 'f' => ParseBool(),
                    'n' => ParseNull(),
                    _ when c == '-' || char.IsDigit(c) => ParseNumber(),
                    _ => throw new FormatException($"Unexpected char '{c}' at position {_pos}.")
                };
            }

            private Dictionary<string, object> ParseObject()
            {
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                _pos++; // '{'
                SkipWhitespace();

                if (Peek('}')) { _pos++; return dict; }

                while (true)
                {
                    SkipWhitespace();
                    string key = ParseString();
                    SkipWhitespace();
                    Expect(':');
                    object val = ParseValue();
                    dict[key] = val;

                    SkipWhitespace();
                    if (Peek('}')) { _pos++; break; }
                    Expect(',');
                }
                return dict;
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _pos++; // '['
                SkipWhitespace();

                if (Peek(']')) { _pos++; return list; }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (Peek(']')) { _pos++; break; }
                    Expect(',');
                }
                return list;
            }

            private string ParseString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (_pos < _src.Length)
                {
                    char c = _src[_pos++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }

                    if (_pos >= _src.Length) throw new FormatException("Unterminated escape.");
                    char esc = _src[_pos++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_pos + 4 > _src.Length) throw new FormatException("Invalid unicode escape.");
                            string hex = _src.Substring(_pos, 4);
                            sb.Append((char)Convert.ToInt32(hex, 16));
                            _pos += 4;
                            break;
                        default:
                            throw new FormatException($"Invalid escape '\\{esc}'.");
                    }
                }
                throw new FormatException("Unterminated string.");
            }

            private object ParseNumber()
            {
                int start = _pos;
                if (_src[_pos] == '-') _pos++;
                while (_pos < _src.Length && char.IsDigit(_src[_pos])) _pos++;

                bool isFloat = false;
                if (_pos < _src.Length && _src[_pos] == '.')
                {
                    isFloat = true;
                    _pos++;
                    while (_pos < _src.Length && char.IsDigit(_src[_pos])) _pos++;
                }
                if (_pos < _src.Length && (_src[_pos] == 'e' || _src[_pos] == 'E'))
                {
                    isFloat = true;
                    _pos++;
                    if (_pos < _src.Length && (_src[_pos] == '+' || _src[_pos] == '-')) _pos++;
                    while (_pos < _src.Length && char.IsDigit(_src[_pos])) _pos++;
                }

                string token = _src.Substring(start, _pos - start);
                if (!isFloat && long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l))
                    return l;
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    return d;

                throw new FormatException($"Invalid number '{token}'.");
            }

            private bool ParseBool()
            {
                if (_src.AsSpan(_pos).StartsWith("true"))  { _pos += 4; return true; }
                if (_src.AsSpan(_pos).StartsWith("false")) { _pos += 5; return false; }
                throw new FormatException($"Invalid boolean at position {_pos}.");
            }

            private object ParseNull()
            {
                if (_src.AsSpan(_pos).StartsWith("null")) { _pos += 4; return null; }
                throw new FormatException($"Invalid null at position {_pos}.");
            }

            private void SkipWhitespace()
            {
                while (_pos < _src.Length && char.IsWhiteSpace(_src[_pos])) _pos++;
            }

            private bool Peek(char expected) => _pos < _src.Length && _src[_pos] == expected;

            private void Expect(char expected)
            {
                if (_pos >= _src.Length || _src[_pos] != expected)
                    throw new FormatException($"Expected '{expected}' at position {_pos}.");
                _pos++;
            }
        }

        // ── Writer ─────────────────────────────────────────────────────────

        private static void WriteValue(StringBuilder sb, object value, bool pretty, int indent)
        {
            switch (value)
            {
                case null:
                    sb.Append("null");
                    break;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    break;
                case string s:
                    WriteString(sb, s);
                    break;
                case int or long or float or double or decimal:
                    sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                    break;
                case IDictionary dict:
                    WriteObject(sb, dict, pretty, indent);
                    break;
                case IEnumerable list:
                    WriteArray(sb, list, pretty, indent);
                    break;
                default:
                    WriteString(sb, value.ToString());
                    break;
            }
        }

        private static void WriteObject(StringBuilder sb, IDictionary dict, bool pretty, int indent)
        {
            sb.Append('{');
            bool first = true;
            foreach (DictionaryEntry entry in dict)
            {
                if (!first) sb.Append(',');
                first = false;
                if (pretty) { sb.Append('\n'); sb.Append(' ', (indent + 1) * 2); }
                WriteString(sb, Convert.ToString(entry.Key, CultureInfo.InvariantCulture));
                sb.Append(pretty ? ": " : ":");
                WriteValue(sb, entry.Value, pretty, indent + 1);
            }
            if (!first && pretty) { sb.Append('\n'); sb.Append(' ', indent * 2); }
            sb.Append('}');
        }

        private static void WriteArray(StringBuilder sb, IEnumerable list, bool pretty, int indent)
        {
            sb.Append('[');
            bool first = true;
            foreach (var item in list)
            {
                if (!first) sb.Append(',');
                first = false;
                if (pretty) { sb.Append('\n'); sb.Append(' ', (indent + 1) * 2); }
                WriteValue(sb, item, pretty, indent + 1);
            }
            if (!first && pretty) { sb.Append('\n'); sb.Append(' ', indent * 2); }
            sb.Append(']');
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            sb.Append('"');
        }
    }
}
