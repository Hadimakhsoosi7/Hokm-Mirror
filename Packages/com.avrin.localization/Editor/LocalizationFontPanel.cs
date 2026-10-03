using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Avrin.Localization.Editor
{
    public sealed class LocalizationFontPanel
    {
        private List<ScanRow> rows = new List<ScanRow>();
        private TMP_FontAsset[] available = Array.Empty<TMP_FontAsset>();
        private string folder = "Assets", search = "", message = "";
        private int language, page;
        private Vector2 scroll;
        private TMP_FontAsset selectedFont;
        private bool showAllFonts;
        public void Draw()
        {
            GUILayout.Label("Fonts by language", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Scan scenes and prefabs, choose an original font, then assign its replacement for a language. Original fonts are preserved. Font switching also supports empty and script-written TMP texts.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                folder = EditorGUILayout.TextField("Scan folder", folder);
                if (GUILayout.Button("Scan all texts & fonts", GUILayout.Width(180), GUILayout.Height(26)))
                {
                    rows = LocalizationScanner.ScanAssets(folder, true, true);
                    available = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                        .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<TMP_FontAsset>().Distinct().OrderBy(x => x.name).ToArray();
                    page = 0;
                    message = rows.Count + " TMP text occurrences · " + rows.Select(x => x.font).Distinct().Count() + " used fonts · " + available.Length + " available TMP fonts. Scene instances and their prefab assets are listed separately.";
                }
            }
            language = EditorGUILayout.Popup("Language to configure", language, LanguageCatalog.Names);
            string code = LanguageCatalog.Codes[language];
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save font rules")) AssetDatabase.SaveAssets();
                if (GUILayout.Button("Preview language in open scenes")) LocalizationScenePreview.Show(code);
                if (GUILayout.Button("Restore preview")) LocalizationScenePreview.Stop();
                if (GUILayout.Button("Export usage CSV"))
                {
                    string path = EditorUtility.SaveFilePanel("Font usage", "", "font-usage", "csv");
                    if (path.Length > 0) Export(path, rows);
                }
            }
            showAllFonts = EditorGUILayout.ToggleLeft("Show available font assets (including unused fonts)", showAllFonts);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (showAllFonts)
                foreach (var font in available) EditorGUILayout.ObjectField(font, typeof(TMP_FontAsset), false);
            foreach (var group in rows.GroupBy(x => x.font).OrderByDescending(x => x.Count()))
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.ObjectField("Original (" + group.Count() + " texts)", group.Key, typeof(TMP_FontAsset), false);
                        if (GUILayout.Button("Show texts", GUILayout.Width(95))) { selectedFont = group.Key; page = 0; }
                    }
                    var style = LocalizationWorkspace.Profile.Find(code);
                    var rules = (style.fontReplacements ?? Array.Empty<FontReplacement>()).ToList();
                    var rule = rules.FirstOrDefault(x => x.source == group.Key);
                    EditorGUI.BeginChangeCheck();
                    var replacement = (TMP_FontAsset)EditorGUILayout.ObjectField(LanguageCatalog.Name(code) + " replacement", rule?.replacement, typeof(TMP_FontAsset), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        LocalizationScenePreview.Stop();
                        Undo.RecordObject(LocalizationWorkspace.Profile, "Change language font rule");
                        rules.RemoveAll(x => x.source == group.Key);
                        if (replacement) rules.Add(new FontReplacement { source = group.Key, replacement = replacement });
                        style.fontReplacements = rules.ToArray(); EditorUtility.SetDirty(LocalizationWorkspace.Profile);
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        int pending = group.Count(x => !x.fontConnected && x.status != "Excluded");
                        using (new EditorGUI.DisabledScope(pending == 0))
                            if (GUILayout.Button("Enable font switching on " + pending + " texts"))
                            {
                                var chosen = group.ToList(); foreach (var row in chosen) row.selected = true;
                                int count = LocalizationScanner.Apply(chosen, LabelAlignment.Preserve, fontOnly: true);
                                message = count + " texts connected for font switching. Save open scenes; saved assets have backups in Library/AvrinLocalizationBackups.";
                            }
                        if (GUILayout.Button("Check glyph coverage")) message = Coverage(group, code);
                    }
                    GUILayout.Label("Effective font: " + (LocalizationWorkspace.Profile.ResolveFont(group.Key, code)?.name ?? "Missing") + " · Specific replacement takes priority over the language's default font.", EditorStyles.wordWrappedMiniLabel);
                }
            }
            GUILayout.Space(10);
            GUILayout.Label("Text usage — " + (selectedFont ? selectedFont.name : "Missing font"), EditorStyles.boldLabel);
            search = EditorGUILayout.TextField("Filter path / text", search);
            var usages = rows.Where(x => x.font == selectedFont && (string.IsNullOrEmpty(search) || (x.assetPath + x.hierarchy + x.text).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            int pages = Math.Max(1, (usages.Count + 29) / 30); page = Math.Min(page, pages - 1);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(page == 0)) if (GUILayout.Button("Previous")) page--;
                GUILayout.Label((page + 1) + " / " + pages + " · " + usages.Count + " texts");
                using (new EditorGUI.DisabledScope(page == pages - 1)) if (GUILayout.Button("Next")) page++;
            }
            foreach (var row in usages.Skip(page * 30).Take(30))
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.SelectableLabel(row.assetPath + "\n" + row.hierarchy, GUILayout.Height(34));
                    EditorGUILayout.SelectableLabel(row.text, EditorStyles.wordWrappedLabel, GUILayout.Height(38));
                    if (GUILayout.Button("Locate asset")) EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(row.assetPath));
                }
            EditorGUILayout.EndScrollView();
        }
        public static string Coverage(IEnumerable<ScanRow> rows, string code)
        {
            var missing = new HashSet<uint>(); int untranslated = 0;
            foreach (var row in rows)
            {
                string value = string.IsNullOrEmpty(row.key) ? "" : LocalizationWorkspace.Value(row.key, code);
                if (string.IsNullOrEmpty(value)) { untranslated++; value = row.text; }
                var font = LocalizationWorkspace.Profile.ResolveFont(row.font, code);
                if (!font) return "Missing font asset. Assign a replacement first.";
                if (!font.HasCharacters(value, out uint[] absent, true, false)) foreach (uint c in absent) missing.Add(c);
            }
            return missing.Count + " missing codepoints in current atlas/fallbacks: " + string.Join(" ", missing.Take(40).Select(x => "U+" + x.ToString("X4")))
                + ". " + untranslated + " texts checked using their authored text because no translation was found. Dynamic fonts may add glyphs at runtime; this read-only check does not change atlases. Review complex scripts visually.";
        }
        public static void Export(string path, IEnumerable<ScanRow> rows)
        {
            var data = new List<string[]> { new[] { "Font", "FontAsset", "Asset", "Hierarchy", "Text", "FontConnected", "TranslationStatus" } };
            data.AddRange(rows.Select(x => new[] { x.font ? x.font.name : "(missing)", AssetDatabase.GetAssetPath(x.font), x.assetPath, x.hierarchy, x.text, x.fontConnected.ToString(), x.status }));
            File.WriteAllText(path, TranslationCsv.Write(data), new System.Text.UTF8Encoding(true));
        }
    }
}
