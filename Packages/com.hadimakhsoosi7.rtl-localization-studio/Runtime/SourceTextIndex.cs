using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace RTLLocalizationStudio
{
    /// <summary>Index authored Persian source strings once; look up only when UI text changes.</summary>
    public static class SourceTextIndex
    {
        public sealed class Match
        {
            public string key;
            public object[] arguments;
        }
        private sealed class Candidate
        {
            public string key, source, anchor;
            public Regex pattern;
            public int[] slots;
            public bool[] text, formatted;
            public bool smart;
            public int weight;
        }
        private static readonly Dictionary<string, List<Candidate>> exact = new Dictionary<string, List<Candidate>>(StringComparer.Ordinal);
        private static readonly List<Candidate> templates = new List<Candidate>();
        private static readonly Dictionary<long, string> keysById = new Dictionary<long, string>();
        private static bool started;
        private static string sourceLanguage;
        private static StringTable translations;
        public static bool IsReady { get; private set; }
        public static event Action Ready;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { exact.Clear(); templates.Clear(); keysById.Clear(); started = IsReady = false; Ready = null; sourceLanguage = null; translations = null; LocalizationSettings.SelectedLocaleChanged -= LoadTranslations; }
        public static string KeyForId(long id) => keysById.TryGetValue(id, out var key) ? key : null;

        public static void Initialize()
        {
            if (started || !Localization.Profile) return;
            started = true;
            var initialization = LocalizationSettings.InitializationOperation;
            if (initialization.IsDone) Load();
            else initialization.Completed += _ => Load();
        }
        private static void Load()
        {
            var locale = LocalizationSettings.AvailableLocales.GetLocale(Localization.Profile.defaultLanguage);
            if (!locale) { started = false; return; }
            var operation = LocalizationSettings.StringDatabase.GetTableAsync(Localization.Profile.table, locale);
            if (operation.IsDone) Loaded(operation);
            else operation.Completed += Loaded;
        }
        private static void Loaded(AsyncOperationHandle<StringTable> operation)
        {
            if (operation.Status != AsyncOperationStatus.Succeeded || !operation.Result) { started = false; return; }
            Rebuild(operation.Result);
            LocalizationSettings.SelectedLocaleChanged -= LoadTranslations;
            LocalizationSettings.SelectedLocaleChanged += LoadTranslations;
            LoadTranslations(LocalizationSettings.SelectedLocale);
        }

        // The selected language is only needed for repeated sources and text arguments. Labels
        // resolve again through Ready once it arrives, so nothing blocks on loading.
        private static void LoadTranslations(Locale locale)
        {
            translations = null;
            if (!locale) return;
            var operation = LocalizationSettings.StringDatabase.GetTableAsync(Localization.Profile.table, locale);
            if (operation.IsDone) Loaded(operation, locale);
            else operation.Completed += result => Loaded(result, locale);
        }
        private static void Loaded(AsyncOperationHandle<StringTable> operation, Locale locale)
        {
            if (operation.Status != AsyncOperationStatus.Succeeded || locale != LocalizationSettings.SelectedLocale) return;
            translations = operation.Result;
            Ready?.Invoke();
        }

        /// <summary>Also supports rebuilding after explicitly replacing translation data.</summary>
        public static void Rebuild(StringTable sourceTable)
        {
            exact.Clear(); templates.Clear(); keysById.Clear();
            sourceLanguage = sourceTable.LocaleIdentifier.Code;
            foreach (var entry in sourceTable.Values)
            {
                if (string.IsNullOrEmpty(entry.Value) || string.IsNullOrEmpty(entry.Key)) continue;
                var candidate = new Candidate { key = entry.Key, source = entry.Value, smart = entry.IsSmart };
                keysById[entry.KeyId] = entry.Key;
                if (!exact.TryGetValue(entry.Value, out var list)) exact[entry.Value] = list = new List<Candidate>();
                list.Add(candidate);
                BuildPattern(candidate);
                if (candidate.pattern != null) templates.Add(candidate);
            }
            IsReady = true;
            Ready?.Invoke();
        }
        private static void BuildPattern(Candidate candidate)
        {
            // {0} accepts numbers only. Free text such as a player name must be opted in with {0:text}.
            var matches = Regex.Matches(candidate.source, @"(?<!\{)\{([0-7])(?::([^{}]+))?\}(?!\})");
            if (matches.Count == 0) return;
            var expression = new StringBuilder("\\A");
            var slots = new List<int>();
            var text = new List<bool>();
            var formatted = new List<bool>();
            int previous = 0, letters = 0, length = 0;
            string anchor = "";
            bool Literal(string literal)
            {
                if (literal.Contains("{") || literal.Contains("}")) return false;
                expression.Append(Regex.Escape(literal));
                letters += literal.Count(char.IsLetter);
                length += literal.Length;
                if (literal.Length > anchor.Length) anchor = literal;
                return true;
            }
            foreach (System.Text.RegularExpressions.Match item in matches)
            {
                if (!Literal(candidate.source.Substring(previous, item.Index - previous))) return;
                int slot = int.Parse(item.Groups[1].Value, CultureInfo.InvariantCulture);
                if (slots.Contains(slot)) expression.Append(@"\k<n" + slot + ">");
                else
                {
                    bool free = item.Groups[2].Value == "text";
                    expression.Append("(?<n" + slot + ">" + (free ? ".+?" :
                        @"[+\-−]?[0-9\u06f0-\u06f9\u0660-\u0669]+(?:[,.\u066c\u066b][0-9\u06f0-\u06f9\u0660-\u0669]+)*") + ")");
                    slots.Add(slot); text.Add(free); formatted.Add(!free && item.Groups[2].Success);
                }
                previous = item.Index + item.Length;
            }
            if (!Literal(candidate.source.Substring(previous))) return;
            // A free slot surrounded by almost nothing would swallow names and chat messages.
            if (text.Contains(true) && letters < 3) return;
            candidate.pattern = new Regex(expression.Append("\\z").ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromMilliseconds(20));
            candidate.slots = slots.ToArray();
            candidate.text = text.ToArray();
            candidate.formatted = formatted.ToArray();
            candidate.anchor = anchor;
            candidate.weight = length * 8 - text.Count(x => x);
        }

        public static bool TryResolve(string source, string preferredKey, out Match result) => TryResolve(source, preferredKey, 0, out result);

        private static bool TryResolve(string source, string preferredKey, int depth, out Match result)
        {
            result = null;
            if (!IsReady || string.IsNullOrEmpty(source)) return false;
            if (exact.TryGetValue(source, out var matches))
            {
                var candidate = matches.FirstOrDefault(x => x.key == preferredKey) ?? Agreed(matches);
                // A raw template needs actual arguments; don't send it to the formatter prematurely.
                if (candidate == null || candidate.pattern != null) return false;
                result = new Match { key = candidate.key, arguments = Array.Empty<object>() };
                return true;
            }
            var best = new List<Candidate>();
            object[] arguments = null;
            foreach (var candidate in templates)
            {
                bool preferred = candidate.key == preferredKey;
                if (!preferred && best.Count > 0 && candidate.weight < best[0].weight) continue;
                if (source.IndexOf(candidate.anchor, StringComparison.Ordinal) < 0) continue;
                System.Text.RegularExpressions.Match match;
                try { match = candidate.pattern.Match(source); }
                catch (RegexMatchTimeoutException) { continue; }
                if (!match.Success || !TryReadArguments(candidate, match, depth, out var args)) continue;
                if (preferred) { result = new Match { key = candidate.key, arguments = args }; return true; }
                // The template with the most fixed wording is the most specific one.
                if (best.Count > 0 && candidate.weight > best[0].weight) best.Clear();
                if (best.Count == 0) arguments = args;
                best.Add(candidate);
            }
            if (best.Count == 0 || best.Any(x => x.source != best[0].source)) return false;
            var agreed = Agreed(best);
            if (agreed == null) return false;
            result = new Match { key = agreed.key, arguments = arguments };
            return true;
        }

        /// <summary>Repeated sources are safe only when every key has the same translation.</summary>
        private static Candidate Agreed(List<Candidate> candidates)
        {
            if (candidates.Count == 1) return candidates[0];
            if (!translations || translations.LocaleIdentifier.Code != Localization.Language) return null;
            string first = translations.GetEntry(candidates[0].key)?.Value;
            return candidates.All(x => translations.GetEntry(x.key)?.Value == first) ? candidates[0] : null;
        }

        private static bool TryReadArguments(Candidate candidate, System.Text.RegularExpressions.Match match, int depth, out object[] args)
        {
            args = new object[candidate.slots.Max() + 1];
            bool sourceSelected = Localization.Language == sourceLanguage;
            for (int i = 0; i < candidate.slots.Length; i++)
            {
                int slot = candidate.slots[i];
                string value = match.Groups["n" + slot].Value;
                if (candidate.text[i]) { args[slot] = depth < 2 ? Translate(value, depth + 1) : value; continue; }
                string number = Localization.FormatDigits(value, DigitStyle.Latin)
                    .Replace('−', '-').Replace('\u066c', ',').Replace('\u066b', '.');
                if (!decimal.TryParse(number, NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out decimal parsed)) return false;
                if (candidate.smart || candidate.formatted[i]) args[slot] = parsed;
                // Keep the digits exactly as written: "05" and "1,000" would lose their form as numbers.
                else if (sourceSelected) args[slot] = value;
                else args[slot] = parsed.ToString(CultureInfo.InvariantCulture) == number ? (object)parsed : number;
            }
            return true;
        }

        /// <summary>
        /// Translates registered source text for places without a label (sharing, notifications, legacy UI).
        /// Unknown text, or text requested before the tables are loaded, is returned unchanged.
        /// </summary>
        public static string Translate(string source) => Translate(source, 0);

        private static string Translate(string source, int depth)
        {
            if (!started && Application.isPlaying) Initialize();
            if (!translations || translations.LocaleIdentifier.Code != Localization.Language || Localization.Language == sourceLanguage ||
                !TryResolve(source, null, depth, out var match)) return source;
            var entry = translations.GetEntry(match.key);
            if (entry == null || string.IsNullOrEmpty(entry.Value)) return source;
            return match.arguments.Length == 0 ? entry.Value : entry.GetLocalizedString(match.arguments);
        }
    }
}
