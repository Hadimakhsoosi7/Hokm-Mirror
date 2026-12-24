using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RTLLocalizationStudio.Editor
{
    /// <summary>Literal extraction; never executes or rewrites game scripts.</summary>
    public static class ScriptSourceExtractor
    {
        private sealed class Literal { public int start, end; public string value; public bool interpolated, nested; }
        /// <summary>Whole phrases assigned directly to a text component, in any language.</summary>
        public static List<string> Extract(string source)
        {
            var literals = new List<Literal>();
            string codeMask = Scan(source, literals);
            var results = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match assignment in Regex.Matches(codeMask, @"\.text\s*=(?!=)|\.SetText\s*\("))
            {
                int expression = assignment.Index + assignment.Length;
                bool method = assignment.Value.Contains("SetText");
                int end = codeMask.IndexOf(';', expression);
                if (end < 0) end = codeMask.Length;
                foreach (var literal in literals.Where(x => x.start >= expression && x.end <= end))
                {
                    if (literal.interpolated || string.IsNullOrWhiteSpace(literal.value) || !literal.value.Any(char.IsLetter)) continue;
                    string before = codeMask.Substring(expression, literal.start - expression).Trim();
                    string after = codeMask.Substring(literal.end, end - literal.end).TrimStart();
                    bool first = before.Length == 0;
                    bool ternary = !method && before.Length > 0 && (before[before.Length - 1] == '?' || before[before.Length - 1] == ':');
                    bool full = method ? first && after.Length > 0 && (after[0] == ',' || after[0] == ')') :
                        (first || ternary) && (after.Length == 0 || after[0] == ':' || after[0] == ')');
                    if (full) results.Add(literal.value);
                    if (method) break;
                }
            }
            return results.ToList();
        }

        /// <summary>
        /// Every phrase in the source script, wherever it is written: returned messages, arrays, toasts,
        /// interpolation and concatenation. Joined values become numbered slots ({0}, or {0:text} for free text).
        /// </summary>
        public static List<string> ExtractSourceLanguage(string source, Func<string, bool> isSourceLanguage)
        {
            var literals = new List<Literal>();
            string mask = Scan(source, literals);
            var results = new HashSet<string>(StringComparer.Ordinal);
            foreach (var literal in literals.Where(x => isSourceLanguage(x.value)))
            {
                if (literal.nested) { results.Add(literal.value); continue; }
                int start = Edge(mask, literal.start - 1, -1) + 1, end = Edge(mask, literal.end, 1);
                if (IsDeveloperText(mask, start) || Regex.IsMatch(mask.Substring(start, literal.start - start), @"\bcase\s*$")) continue;
                results.Add(Join(mask, literals, literal, start, end));
            }
            return results.ToList();
        }

        // Walks to the edge of the expression around a literal, stepping over balanced brackets.
        private static int Edge(string mask, int i, int step)
        {
            string open = step > 0 ? "([{" : ")]}", close = step > 0 ? ")]}" : "([{";
            int depth = 0;
            for (; i >= 0 && i < mask.Length; i += step)
            {
                char c = mask[i];
                if (depth == 0 && (close.IndexOf(c) >= 0 || ",;?:=<>&|{}".IndexOf(c) >= 0)) break;
                if (open.IndexOf(c) >= 0) depth++;
                else if (close.IndexOf(c) >= 0) depth--;
            }
            return i;
        }

        // Inspector attributes, log calls and string comparisons are never shown to players.
        private static bool IsDeveloperText(string mask, int start)
        {
            if (Regex.IsMatch(mask.Substring(Math.Max(0, start - 3), Math.Min(3, start)), @"[=!]=\s*$")) return true;
            int depth = 0;
            for (int i = start - 1; i >= 0 && ";{}".IndexOf(mask[i]) < 0; i--)
            {
                if (mask[i] == ')') depth++;
                else if (mask[i] == '(' && depth-- == 0)
                {
                    depth = 0;
                    string call = mask.Substring(Math.Max(0, i - 80), Math.Min(80, i));
                    if (Regex.IsMatch(call, @"(?:\bLog\w*|\.(?:Contains|StartsWith|EndsWith|IndexOf|Replace|Split|Trim\w*))\s*$") ||
                        Regex.IsMatch(call, @"[\[,]\s*(?:\w+\.)*(?:Header|Tooltip|ContextMenu|MenuItem|InspectorName|Obsolete|AddComponentMenu|CreateAssetMenu)\s*$")) return true;
                }
            }
            return false;
        }

        private static string Join(string mask, List<Literal> literals, Literal literal, int start, int end)
        {
            var phrase = new StringBuilder();
            int slot = 0, depth = 0, from = start;
            for (int i = start; i <= end; i++)
            {
                if (i < end && "([{".IndexOf(mask[i]) >= 0) depth++;
                else if (i < end && ")]}".IndexOf(mask[i]) >= 0) depth--;
                if (i < end && (depth != 0 || mask[i] != '+')) continue;
                var inside = literals.Where(x => !x.nested && x.start >= from && x.end <= i).ToList();
                string code = Regex.Replace(mask.Substring(from, i - from), @"\b(?:return|yield|await|throw|in)\b", "");
                if (inside.Count == 1 && code.Trim().Length == 0)
                {
                    int offset = slot;
                    string part = inside[0].interpolated ? Regex.Replace(inside[0].value, @"\{(\d+)(:text)?\}", m =>
                    {
                        int index = offset + int.Parse(m.Groups[1].Value);
                        slot = Math.Max(slot, index + 1);
                        return "{" + index + m.Groups[2].Value + "}";
                    }) : inside[0].value;
                    phrase.Append(part);
                }
                // The literal is processed by a call, so the joined sentence cannot be predicted.
                else if (inside.Contains(literal)) return literal.value;
                else phrase.Append("{" + slot++ + ":text}");
                from = i + 1;
            }
            return phrase.ToString();
        }

        private static int SkipHole(string source, int i, List<Literal> literals)
        {
            int depth = 1;
            while (i < source.Length && depth > 0)
            {
                char c = source[i];
                if (c == '\'') { i++; while (i < source.Length) { if (source[i++] == '\\') i++; else if (source[i - 1] == '\'') break; } continue; }
                if (c == '"')
                {
                    // Phrases inside a hole are arguments of the outer phrase and are translated separately.
                    int end = i + 1;
                    while (end < source.Length && source[end] != '"') end += source[end] == '\\' ? 2 : 1;
                    end = Math.Min(end, source.Length);
                    literals.Add(new Literal { start = i, end = end, value = source.Substring(i + 1, Math.Max(0, end - i - 1)), nested = true });
                    i = end + 1; continue;
                }
                if (c == '{' || c == '(' || c == '[') depth++;
                else if (c == '}' || c == ')' || c == ']') depth--;
                i++;
            }
            return Math.Min(i, source.Length);
        }

        // Blanks strings and comments out of the code and collects the string literals.
        private static string Scan(string source, List<Literal> literals)
        {
            var mask = source.ToCharArray();
            void Hide(int start, int end) { for (int j = start; j < end; j++) if (mask[j] != '\n' && mask[j] != '\r') mask[j] = ' '; }
            for (int i = 0; i < source.Length;)
            {
                int start = i;
                if (i + 1 < source.Length && source[i] == '/' && source[i + 1] == '/')
                { while (i < source.Length && source[i] != '\n') i++; Hide(start, i); continue; }
                if (i + 1 < source.Length && source[i] == '/' && source[i + 1] == '*')
                { int end = source.IndexOf("*/", i + 2, StringComparison.Ordinal); i = end < 0 ? source.Length : end + 2; Hide(start, i); continue; }
                if (source[i] == '\'')
                {
                    i++;
                    while (i < source.Length) { if (source[i++] == '\\' && i < source.Length) i++; else if (source[i - 1] == '\'') break; }
                    Hide(start, i); continue;
                }
                bool verbatim = false, interpolated = false;
                int quote = i;
                if (source[quote] == '@' || source[quote] == '$')
                {
                    for (int n = 0; n < 2 && quote < source.Length && (source[quote] == '@' || source[quote] == '$'); n++)
                    { verbatim |= source[quote] == '@'; interpolated |= source[quote] == '$'; quote++; }
                }
                if (quote >= source.Length || source[quote] != '"') { i++; continue; }
                i = quote + 1;
                var value = new StringBuilder();
                bool valid = true, closed = false;
                int holes = 0;
                while (i < source.Length)
                {
                    char c = source[i++];
                    if (c == '"')
                    {
                        if (verbatim && i < source.Length && source[i] == '"') { value.Append('"'); i++; continue; }
                        closed = true; break;
                    }
                    if (interpolated && (c == '{' || c == '}'))
                    {
                        if (i < source.Length && source[i] == c) { value.Append(c); i++; continue; }
                        int holeStart = i;
                        if (c == '{') i = SkipHole(source, i, literals);
                        string hole = source.Substring(holeStart, Math.Max(0, i - holeStart - 1));
                        // A numeric format such as :N0 proves a number; everything else may be text.
                        bool number = Regex.IsMatch(hole, @":(?:[NDFnd]\d*|[0#.,]+)$");
                        value.Append('{').Append(holes++).Append(number ? "}" : ":text}");
                        continue;
                    }
                    if (c == '\\' && !verbatim)
                    {
                        if (i >= source.Length) { valid = false; break; }
                        char escaped = source[i++];
                        switch (escaped)
                        {
                            case 'n': value.Append('\n'); break;
                            case 'r': value.Append('\r'); break;
                            case 't': value.Append('\t'); break;
                            case '0': value.Append('\0'); break;
                            case '\\': value.Append('\\'); break;
                            case '"': value.Append('"'); break;
                            case '\'': value.Append('\''); break;
                            case 'u':
                                if (i + 4 <= source.Length && int.TryParse(source.Substring(i, 4), System.Globalization.NumberStyles.HexNumber, null, out int code))
                                { value.Append((char)code); i += 4; } else valid = false;
                                break;
                            default: valid = false; break;
                        }
                    }
                    else value.Append(c);
                }
                Hide(start, i);
                if (valid && closed) literals.Add(new Literal { start = start, end = i, value = value.ToString(), interpolated = interpolated });
            }
            return new string(mask);
        }
    }
}
