namespace Game.Gameplay
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// A small JSON reader for the simulator's exported policy (<see cref="MlpPolicy"/>), whose nested
    /// arrays of weights <c>JsonUtility</c> cannot read. It gives objects as
    /// <c>Dictionary&lt;string, object&gt;</c>, arrays as <c>List&lt;object&gt;</c>, numbers as
    /// <c>double</c>, and strings, booleans and null as themselves; malformed text throws a
    /// <see cref="FormatException"/> naming the place. Meant for loading, not for a frame.
    /// </summary>
    internal static class JsonReader
    {
        /// <summary>The value <paramref name="text"/> holds.</summary>
        public static object Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }
            int at = 0;
            object value = Value(text, ref at);
            SkipSpace(text, ref at);
            if (at != text.Length)
            {
                throw Malformed(text, at, "text after the value");
            }
            return value;
        }

        private static object Value(string s, ref int at)
        {
            SkipSpace(s, ref at);
            if (at >= s.Length)
            {
                throw Malformed(s, at, "a value");
            }
            switch (s[at])
            {
                case '{':
                    return ReadObject(s, ref at);
                case '[':
                    return ReadArray(s, ref at);
                case '"':
                    return ReadString(s, ref at);
                case 't':
                    return ReadLiteral(s, ref at, "true", true);
                case 'f':
                    return ReadLiteral(s, ref at, "false", false);
                case 'n':
                    return ReadLiteral(s, ref at, "null", null);
                default:
                    return ReadNumber(s, ref at);
            }
        }

        private static Dictionary<string, object> ReadObject(string s, ref int at)
        {
            var members = new Dictionary<string, object>();
            at++;
            SkipSpace(s, ref at);
            if (at < s.Length && s[at] == '}')
            {
                at++;
                return members;
            }
            while (true)
            {
                SkipSpace(s, ref at);
                if (at >= s.Length || s[at] != '"')
                {
                    throw Malformed(s, at, "a member's name");
                }
                string name = ReadString(s, ref at);
                SkipSpace(s, ref at);
                Expect(s, ref at, ':');
                members[name] = Value(s, ref at);
                SkipSpace(s, ref at);
                if (at < s.Length && s[at] == ',')
                {
                    at++;
                    continue;
                }
                Expect(s, ref at, '}');
                return members;
            }
        }

        private static List<object> ReadArray(string s, ref int at)
        {
            var items = new List<object>();
            at++;
            SkipSpace(s, ref at);
            if (at < s.Length && s[at] == ']')
            {
                at++;
                return items;
            }
            while (true)
            {
                items.Add(Value(s, ref at));
                SkipSpace(s, ref at);
                if (at < s.Length && s[at] == ',')
                {
                    at++;
                    continue;
                }
                Expect(s, ref at, ']');
                return items;
            }
        }

        private static string ReadString(string s, ref int at)
        {
            var text = new StringBuilder();
            at++;
            while (at < s.Length)
            {
                char c = s[at++];
                if (c == '"')
                {
                    return text.ToString();
                }
                if (c != '\\')
                {
                    text.Append(c);
                    continue;
                }
                if (at >= s.Length)
                {
                    break;
                }
                char escaped = s[at++];
                switch (escaped)
                {
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'u':
                        if (at + 4 > s.Length)
                        {
                            throw Malformed(s, at, "four hex digits");
                        }
                        text.Append((char)int.Parse(s.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        at += 4;
                        break;
                    default: text.Append(escaped); break;
                }
            }
            throw Malformed(s, at, "the end of a string");
        }

        private static double ReadNumber(string s, ref int at)
        {
            int start = at;
            while (at < s.Length && "+-0123456789.eE".IndexOf(s[at]) >= 0)
            {
                at++;
            }
            if (at == start
                || !double.TryParse(s.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                throw Malformed(s, start, "a number");
            }
            return value;
        }

        private static object ReadLiteral(string s, ref int at, string word, object value)
        {
            if (string.CompareOrdinal(s, at, word, 0, word.Length) != 0)
            {
                throw Malformed(s, at, word);
            }
            at += word.Length;
            return value;
        }

        private static void Expect(string s, ref int at, char c)
        {
            if (at >= s.Length || s[at] != c)
            {
                throw Malformed(s, at, $"'{c}'");
            }
            at++;
        }

        private static void SkipSpace(string s, ref int at)
        {
            while (at < s.Length && char.IsWhiteSpace(s[at]))
            {
                at++;
            }
        }

        private static FormatException Malformed(string s, int at, string expected) =>
            new FormatException($"JSON: expected {expected} at character {at} of {s.Length}");
    }
}
