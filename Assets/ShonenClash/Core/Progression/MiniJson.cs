using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ShonenClash.Core.Progression
{
    /// <summary>
    /// Lecteur JSON minimaliste, sans réflexion ni bibliothèque. Produit un arbre d'objets :
    /// Dictionary&lt;string, object&gt;, List&lt;object&gt;, string, double, bool ou null.
    /// Rejette tout texte mal formé (le profil corrompu est alors remplacé par un profil neuf).
    /// </summary>
    internal static class MiniJsonReader
    {
        const int MaxDepth = 32;

        public static bool TryParse(string text, out object value)
        {
            value = null;
            if (string.IsNullOrEmpty(text)) return false;
            var parser = new Parser(text);
            try
            {
                parser.SkipWhitespace();
                value = parser.ReadValue(0);
                parser.SkipWhitespace();
                if (!parser.AtEnd) { value = null; return false; }
                return true;
            }
            catch (FormatException)
            {
                value = null;
                return false;
            }
        }

        sealed class Parser
        {
            readonly string _s;
            int _i;

            public Parser(string s) { _s = s; }

            public bool AtEnd => _i >= _s.Length;

            public void SkipWhitespace()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') _i++;
                    else break;
                }
            }

            public object ReadValue(int depth)
            {
                if (depth > MaxDepth) throw new FormatException("trop profond");
                if (AtEnd) throw new FormatException("fin inattendue");
                char c = _s[_i];
                switch (c)
                {
                    case '{': return ReadObject(depth);
                    case '[': return ReadArray(depth);
                    case '"': return ReadString();
                    case 't': ExpectWord("true"); return true;
                    case 'f': ExpectWord("false"); return false;
                    case 'n': ExpectWord("null"); return null;
                    default: return ReadNumber();
                }
            }

            void ExpectWord(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0) throw new FormatException("mot inattendu");
                _i += word.Length;
            }

            Dictionary<string, object> ReadObject(int depth)
            {
                var result = new Dictionary<string, object>(StringComparer.Ordinal);
                _i++; // {
                SkipWhitespace();
                if (!AtEnd && _s[_i] == '}') { _i++; return result; }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _s[_i] != '"') throw new FormatException("clé attendue");
                    string key = ReadString();
                    SkipWhitespace();
                    if (AtEnd || _s[_i] != ':') throw new FormatException("':' attendu");
                    _i++;
                    SkipWhitespace();
                    result[key] = ReadValue(depth + 1);
                    SkipWhitespace();
                    if (AtEnd) throw new FormatException("objet non fermé");
                    char c = _s[_i++];
                    if (c == '}') return result;
                    if (c != ',') throw new FormatException("',' attendue");
                }
            }

            List<object> ReadArray(int depth)
            {
                var result = new List<object>();
                _i++; // [
                SkipWhitespace();
                if (!AtEnd && _s[_i] == ']') { _i++; return result; }
                while (true)
                {
                    SkipWhitespace();
                    result.Add(ReadValue(depth + 1));
                    SkipWhitespace();
                    if (AtEnd) throw new FormatException("tableau non fermé");
                    char c = _s[_i++];
                    if (c == ']') return result;
                    if (c != ',') throw new FormatException("',' attendue");
                }
            }

            string ReadString()
            {
                _i++; // "
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) throw new FormatException("chaîne non fermée");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c < ' ') throw new FormatException("caractère de contrôle");
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) throw new FormatException("échappement tronqué");
                    char e = _s[_i++];
                    switch (e)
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
                            if (_i + 4 > _s.Length) throw new FormatException("\\u tronqué");
                            int code = 0;
                            for (int k = 0; k < 4; k++)
                            {
                                int digit = HexValue(_s[_i + k]);
                                if (digit < 0) throw new FormatException("\\u invalide");
                                code = code * 16 + digit;
                            }
                            _i += 4;
                            sb.Append((char)code);
                            break;
                        default: throw new FormatException("échappement inconnu");
                    }
                }
            }

            static int HexValue(char c)
            {
                if (c >= '0' && c <= '9') return c - '0';
                if (c >= 'a' && c <= 'f') return c - 'a' + 10;
                if (c >= 'A' && c <= 'F') return c - 'A' + 10;
                return -1;
            }

            double ReadNumber()
            {
                int start = _i;
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E') _i++;
                    else break;
                }
                if (_i == start) throw new FormatException("valeur inattendue");
                if (!double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)
                    || double.IsNaN(d) || double.IsInfinity(d))
                    throw new FormatException("nombre invalide");
                return d;
            }
        }
    }

    /// <summary>Écrivain JSON minimaliste (compact), gère les virgules et l'échappement des chaînes.</summary>
    internal sealed class MiniJsonWriter
    {
        readonly StringBuilder _sb = new StringBuilder();
        // Pour chaque niveau ouvert : vrai si au moins un élément a déjà été écrit.
        readonly Stack<bool> _hasItems = new Stack<bool>();
        bool _afterName;

        public override string ToString() => _sb.ToString();

        void BeforeValue()
        {
            if (_afterName) { _afterName = false; return; }
            if (_hasItems.Count > 0)
            {
                if (_hasItems.Pop()) _sb.Append(',');
                _hasItems.Push(true);
            }
        }

        public void BeginObject() { BeforeValue(); _sb.Append('{'); _hasItems.Push(false); }
        public void EndObject() { _hasItems.Pop(); _sb.Append('}'); }
        public void BeginArray() { BeforeValue(); _sb.Append('['); _hasItems.Push(false); }
        public void EndArray() { _hasItems.Pop(); _sb.Append(']'); }

        /// <summary>Écrit une clé d'objet ; la valeur doit suivre immédiatement.</summary>
        public void Name(string name)
        {
            BeforeValue();
            WriteString(name);
            _sb.Append(':');
            _afterName = true;
        }

        public void Value(string value)
        {
            BeforeValue();
            if (value == null) _sb.Append("null");
            else WriteString(value);
        }

        public void Value(long value) { BeforeValue(); _sb.Append(value.ToString(CultureInfo.InvariantCulture)); }
        public void Value(bool value) { BeforeValue(); _sb.Append(value ? "true" : "false"); }

        public void Value(float value)
        {
            BeforeValue();
            if (float.IsNaN(value) || float.IsInfinity(value)) _sb.Append('0');
            else _sb.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        void WriteString(string s)
        {
            _sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': _sb.Append("\\\""); break;
                    case '\\': _sb.Append("\\\\"); break;
                    case '\n': _sb.Append("\\n"); break;
                    case '\r': _sb.Append("\\r"); break;
                    case '\t': _sb.Append("\\t"); break;
                    default:
                        if (c < ' ') _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else _sb.Append(c);
                        break;
                }
            }
            _sb.Append('"');
        }
    }
}
