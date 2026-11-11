using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AZSoftStudio.UIWeaver
{
    /// <summary>A small allocation-bounded-by-input JSON value tree used to preserve schema 4 values.</summary>
    [Serializable]
    public sealed class UIWJsonValue
    {
        public enum ValueKind { Null, Boolean, Number, String, Array, Object }
        public ValueKind Kind;
        public string Scalar;
        public List<UIWJsonValue> Items;
        public List<UIWJsonProperty> Properties;

        public UIWJsonValue Get(string key)
        {
            if (Kind != ValueKind.Object || Properties == null) return null;
            for (int i = 0; i < Properties.Count; i++)
                if (string.Equals(Properties[i].Name, key, StringComparison.Ordinal)) return Properties[i].Value;
            return null;
        }

        public bool Has(string key)
        {
            if (Kind != ValueKind.Object || Properties == null) return false;
            for (int i = 0; i < Properties.Count; i++)
                if (string.Equals(Properties[i].Name, key, StringComparison.Ordinal)) return true;
            return false;
        }

        public bool TryGetString(out string value)
        {
            value = Scalar;
            return Kind == ValueKind.String;
        }

        public bool TryGetNumber(out double value)
        {
            value = 0;
            return Kind == ValueKind.Number && double.TryParse(Scalar, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        public string ToJson(bool prettyPrint = true)
        {
            var builder = new StringBuilder();
            Write(builder, this, prettyPrint, 0);
            return builder.ToString();
        }

        public static bool TryParse(string json, out UIWJsonValue value, out string error)
        {
            value = null;
            error = null;
            try
            {
                var parser = new Parser(json);
                value = parser.Parse();
                return true;
            }
            catch (FormatException exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static void Write(StringBuilder output, UIWJsonValue value, bool pretty, int depth)
        {
            switch (value.Kind)
            {
                case ValueKind.Null: output.Append("null"); break;
                case ValueKind.Boolean: output.Append(value.Scalar); break;
                case ValueKind.Number: output.Append(value.Scalar); break;
                case ValueKind.String: WriteString(output, value.Scalar); break;
                case ValueKind.Array:
                    output.Append('[');
                    for (int i = 0; i < value.Items.Count; i++)
                    {
                        if (i > 0) output.Append(',');
                        NewLine(output, pretty, depth + 1);
                        Write(output, value.Items[i], pretty, depth + 1);
                    }
                    if (value.Items.Count > 0) NewLine(output, pretty, depth);
                    output.Append(']');
                    break;
                case ValueKind.Object:
                    output.Append('{');
                    for (int i = 0; i < value.Properties.Count; i++)
                    {
                        if (i > 0) output.Append(',');
                        NewLine(output, pretty, depth + 1);
                        WriteString(output, value.Properties[i].Name);
                        output.Append(pretty ? ": " : ":");
                        Write(output, value.Properties[i].Value, pretty, depth + 1);
                    }
                    if (value.Properties.Count > 0) NewLine(output, pretty, depth);
                    output.Append('}');
                    break;
                default: throw new InvalidOperationException("Unknown JSON value kind.");
            }
        }

        private static void NewLine(StringBuilder output, bool pretty, int depth)
        {
            if (!pretty) return;
            output.Append('\n');
            output.Append(' ', depth * 2);
        }

        private static void WriteString(StringBuilder output, string value)
        {
            output.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': output.Append("\\\""); break;
                    case '\\': output.Append("\\\\"); break;
                    case '\b': output.Append("\\b"); break;
                    case '\f': output.Append("\\f"); break;
                    case '\n': output.Append("\\n"); break;
                    case '\r': output.Append("\\r"); break;
                    case '\t': output.Append("\\t"); break;
                    default:
                        if (c < 0x20) output.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else output.Append(c);
                        break;
                }
            }
            output.Append('"');
        }

        private sealed class Parser
        {
            private readonly string _text;
            private int _index;
            private int _nodes;
            private const int MaxDepth = 128;
            private const int MaxNodes = 1000000;
            private const int MaxCharacters = 33554432;

            public Parser(string text)
            {
                if (string.IsNullOrWhiteSpace(text)) throw new FormatException("The UIW JSON is empty.");
                if (text.Length > MaxCharacters) throw new FormatException("The UIW JSON exceeds the 32 MB parser limit. Simplify or split the document before analysis.");
                _text = text;
            }

            public UIWJsonValue Parse()
            {
                SkipWhitespace();
                UIWJsonValue result = ReadValue(0);
                SkipWhitespace();
                if (_index != _text.Length) Fail("Unexpected content after the JSON value");
                return result;
            }

            private UIWJsonValue ReadValue(int depth)
            {
                if (depth > MaxDepth) Fail("JSON nesting exceeds the supported depth of " + MaxDepth + ".");
                if (++_nodes > MaxNodes) Fail("The JSON document exceeds the supported node count of " + MaxNodes + ". Simplify or split the document.");
                SkipWhitespace();
                if (_index >= _text.Length) Fail("Unexpected end of JSON.");
                char c = _text[_index];
                if (c == '{') return ReadObject(depth + 1);
                if (c == '[') return ReadArray(depth + 1);
                if (c == '"') return new UIWJsonValue { Kind = ValueKind.String, Scalar = ReadString() };
                if (c == 't') { ReadLiteral("true"); return new UIWJsonValue { Kind = ValueKind.Boolean, Scalar = "true" }; }
                if (c == 'f') { ReadLiteral("false"); return new UIWJsonValue { Kind = ValueKind.Boolean, Scalar = "false" }; }
                if (c == 'n') { ReadLiteral("null"); return new UIWJsonValue { Kind = ValueKind.Null }; }
                return ReadNumber();
            }

            private UIWJsonValue ReadObject(int depth)
            {
                _index++;
                var result = new UIWJsonValue { Kind = ValueKind.Object, Properties = new List<UIWJsonProperty>() };
                var names = new HashSet<string>(StringComparer.Ordinal);
                SkipWhitespace();
                if (Take('}')) return result;
                while (true)
                {
                    SkipWhitespace();
                    if (_index >= _text.Length || _text[_index] != '"') Fail("Object keys must be quoted strings.");
                    string key = ReadString();
                    if (!names.Add(key)) Fail("Duplicate JSON object key '" + key + "'.");
                    SkipWhitespace();
                    Expect(':');
                    result.Properties.Add(new UIWJsonProperty { Name = key, Value = ReadValue(depth) });
                    SkipWhitespace();
                    if (Take('}')) return result;
                    Expect(',');
                }
            }

            private UIWJsonValue ReadArray(int depth)
            {
                _index++;
                var result = new UIWJsonValue { Kind = ValueKind.Array, Items = new List<UIWJsonValue>() };
                SkipWhitespace();
                if (Take(']')) return result;
                while (true)
                {
                    result.Items.Add(ReadValue(depth));
                    SkipWhitespace();
                    if (Take(']')) return result;
                    Expect(',');
                }
            }

            private UIWJsonValue ReadNumber()
            {
                int start = _index;
                if (Take('-') && _index >= _text.Length) Fail("Incomplete number.");
                if (Take('0'))
                {
                    if (_index < _text.Length && char.IsDigit(_text[_index])) Fail("Leading zeroes are not valid JSON numbers.");
                }
                else
                {
                    if (_index >= _text.Length || _text[_index] < '1' || _text[_index] > '9') Fail("Expected a JSON value.");
                    while (_index < _text.Length && char.IsDigit(_text[_index])) _index++;
                }
                if (Take('.'))
                {
                    int fraction = _index;
                    while (_index < _text.Length && char.IsDigit(_text[_index])) _index++;
                    if (fraction == _index) Fail("A decimal point must be followed by digits.");
                }
                if (Take('e') || Take('E'))
                {
                    if (!Take('+')) Take('-');
                    int exponent = _index;
                    while (_index < _text.Length && char.IsDigit(_text[_index])) _index++;
                    if (exponent == _index) Fail("An exponent must contain digits.");
                }
                string number = _text.Substring(start, _index - start);
                double parsed;
                if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) || double.IsNaN(parsed) || double.IsInfinity(parsed))
                    Fail("JSON numbers must be finite and representable.");
                return new UIWJsonValue { Kind = ValueKind.Number, Scalar = number };
            }

            private string ReadString()
            {
                Expect('"');
                var result = new StringBuilder();
                while (_index < _text.Length)
                {
                    char c = _text[_index++];
                    if (c == '"') return result.ToString();
                    if (c < 0x20) Fail("Unescaped control character in string.");
                    if (c != '\\') { result.Append(c); continue; }
                    if (_index >= _text.Length) Fail("Incomplete string escape.");
                    char escape = _text[_index++];
                    switch (escape)
                    {
                        case '"': result.Append('"'); break;
                        case '\\': result.Append('\\'); break;
                        case '/': result.Append('/'); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        case 'u':
                            if (_index + 4 > _text.Length) Fail("Incomplete Unicode escape.");
                            int code;
                            if (!int.TryParse(_text.Substring(_index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code)) Fail("Invalid Unicode escape.");
                            result.Append((char)code);
                            _index += 4;
                            break;
                        default: Fail("Invalid string escape."); break;
                    }
                }
                Fail("Unterminated string.");
                return null;
            }

            private void ReadLiteral(string literal)
            {
                if (_index + literal.Length > _text.Length || string.CompareOrdinal(_text, _index, literal, 0, literal.Length) != 0) Fail("Invalid JSON literal.");
                _index += literal.Length;
            }
            private void SkipWhitespace() { while (_index < _text.Length && (_text[_index] == ' ' || _text[_index] == '\t' || _text[_index] == '\r' || _text[_index] == '\n')) _index++; }
            private bool Take(char c) { if (_index < _text.Length && _text[_index] == c) { _index++; return true; } return false; }
            private void Expect(char c) { if (!Take(c)) Fail("Expected '" + c + "'."); }
            private void Fail(string message) { throw new FormatException(message + " At character " + _index + "."); }
        }
    }

    [Serializable]
    public sealed class UIWJsonProperty
    {
        public string Name;
        public UIWJsonValue Value;
    }
}
