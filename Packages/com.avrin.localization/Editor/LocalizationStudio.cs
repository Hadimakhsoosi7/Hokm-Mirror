using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Avrin.Localization.Editor
{
    public sealed class LocalizationStudio : EditorWindow
    {
        private readonly string[] tabs = { "Overview", "Bulk setup", "Translations", "Code audit", "Fonts", "Guide" };
        private readonly LocalizationFontPanel fontPanel = new LocalizationFontPanel();
        private int previewLanguage;
        private int tab, scope, page, language;
        private string search = "", folder = "Assets/_Prefabs", notice = "", newKey = "", source = "";
        private string scriptFolder = "Assets/_Scripts";
        private bool scenes, prefabs = true, onlyMissing;
        private LabelAlignment alignment;
        private Vector2 scroll;
        private List<ScanRow> rows = new List<ScanRow>();
        private List<string> findings = new List<string>();
        private List<string> scriptPhrases = new List<string>();
        private TranslationImport import;
        private UnityEditor.Editor profileEditor;
        private const int PageSize = 40;
        private GUIStyle headingStyle, subtitle, card, wrap;
        private Color Accent => new Color(0.27f, 0.79f, 0.68f);

        [MenuItem("Tools/Avrin/Localization Studio", priority = 1)]
        public static void Open()
        {
            var window = GetWindow<LocalizationStudio>();
            window.titleContent = new GUIContent("Localization Studio", EditorGUIUtility.IconContent("d_Locale Icon").image);
            window.minSize = new Vector2(900, 620);
        }
        private void OnDisable() { LocalizationScenePreview.Stop(); if (profileEditor) DestroyImmediate(profileEditor); }
        private void Styles()
        {
            if (headingStyle != null) return;
            headingStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 25, normal = { textColor = Color.white } };
            subtitle = new GUIStyle(EditorStyles.label) { normal = { textColor = new Color(.70f, .77f, .82f) } };
            card = new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(16, 16, 12, 12), margin = new RectOffset(0, 0, 5, 8) };
            wrap = new GUIStyle(EditorStyles.wordWrappedLabel) { richText = true };
        }
        private void OnGUI()
        {
            Styles();
            var header = GUILayoutUtility.GetRect(0, 88, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(header, new Color(.075f, .105f, .145f));
            EditorGUI.DrawRect(new Rect(header.x, header.y, 5, header.height), Accent);
            GUI.Label(new Rect(24, header.y + 15, 650, 34), "Localization Studio", headingStyle);
            GUI.Label(new Rect(26, header.y + 54, 750, 20), "AVRIN  /  Persian first  /  " + LanguageCatalog.Codes.Length + " languages  /  Reusable Unity package", subtitle);
            GUILayout.Space(10);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                int next = GUILayout.Toolbar(tab, tabs, GUILayout.Height(31));
                if (next != tab) { tab = next; page = 0; search = ""; scroll = Vector2.zero; }
                GUILayout.Space(16);
            }
            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(18, 18, 12, 12) }))
            {
                if (!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice, MessageType.Info);
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                { EditorGUILayout.HelpBox("Exit Play Mode to edit localization assets and bindings.", MessageType.Info); return; }
                try
                {
                    ScenePreviewToolbar();
                    if (tab == 0) Overview();
                    else if (!LocalizationWorkspace.Collection && tab != 5)
                    { EditorGUILayout.HelpBox("Create the localization workspace from Overview first.", MessageType.Info); }
                    else if (tab == 1) Bulk();
                    else if (tab == 2) Translations();
                    else if (tab == 3) Audit();
                    else if (tab == 4) fontPanel.Draw();
                    else Guide();
                }
                catch (ExitGUIException) { throw; }
                catch (Exception ex) { notice = ex.Message; Debug.LogException(ex); }
            }
        }
        private void Heading(string heading, string description)
        {
            GUILayout.Label(heading, EditorStyles.boldLabel);
            GUILayout.Label(description, wrap);
            GUILayout.Space(8);
        }
        private void ScenePreviewToolbar()
        {
            if (!LocalizationWorkspace.Collection) return;
            using (new EditorGUILayout.VerticalScope(card))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("SCENE LANGUAGE", EditorStyles.miniBoldLabel, GUILayout.Width(125));
                    PreviewButton("Persian / FA", "fa");
                    PreviewButton("English / EN", "en");
                    PreviewButton("Arabic / AR", "ar");
                    previewLanguage = EditorGUILayout.Popup(previewLanguage, LanguageCatalog.Names, GUILayout.Width(165));
                    PreviewButton("Preview", LocalizationWorkspace.Codes[previewLanguage]);
                    using (new EditorGUI.DisabledScope(!LocalizationScenePreview.IsActive))
                        if (GUILayout.Button("Restore", GUILayout.Height(28), GUILayout.Width(80))) LocalizationScenePreview.Stop();
                }
                string status = LocalizationScenePreview.IsActive
                    ? "Preview: " + LocalizationScenePreview.LabelCount + " labels  ·  " + LocalizationScenePreview.FallbackCount + " Persian fallbacks"
                    : "One click previews all connected texts in open scenes and Prefab Mode, including inactive objects.";
                GUILayout.Label(status, EditorStyles.wordWrappedMiniLabel);
                if (LocalizationScenePreview.UnformattedCount > 0)
                    GUILayout.Label(LocalizationScenePreview.UnformattedCount + " dynamic templates need runtime arguments; their placeholders remain visible.", EditorStyles.wordWrappedMiniLabel);
            }
        }
        private void PreviewButton(string caption, string code)
        {
            var old = GUI.backgroundColor;
            if (LocalizationScenePreview.IsActive && LocalizationScenePreview.Language == code) GUI.backgroundColor = Accent;
            if (GUILayout.Button(new GUIContent(caption, "Preview this language in Scene/Game view. Click again to refresh translations."), GUILayout.Height(28)))
            { LocalizationScenePreview.Show(code); notice = ""; }
            GUI.backgroundColor = old;
        }
        private bool Primary(string text)
        {
            var old = GUI.backgroundColor; GUI.backgroundColor = Accent;
            bool clicked = GUILayout.Button(text, GUILayout.Height(30));
            GUI.backgroundColor = old; return clicked;
        }
        private void Overview()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUILayout.VerticalScope(card))
            {
                Heading("01  Create your workspace", "Configure all " + LanguageCatalog.Codes.Length + " languages, Persian fallback, preloaded tables and saved language selection.");
                if (Primary(LocalizationWorkspace.Collection ? "Check / repair workspace" : "Set up localization"))
                { LocalizationWorkspace.Setup(); notice = "Workspace is ready. Open Bulk setup to connect your texts."; }
            }
            if (LocalizationWorkspace.Collection)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    Metric("SOURCE KEYS", LocalizationWorkspace.Collection.SharedData.Entries.Count.ToString());
                    foreach (string code in new[] { "en", "ar" })
                    {
                        int total = LocalizationWorkspace.Collection.SharedData.Entries.Count;
                        int done = LocalizationWorkspace.Collection.SharedData.Entries.Count(x => !string.IsNullOrWhiteSpace(LocalizationWorkspace.Value(x.Key, code)));
                        Metric(code == "en" ? "ENGLISH" : "ARABIC", done + " / " + total);
                    }
                }
                using (new EditorGUILayout.VerticalScope(card))
                {
                    Heading("Language styles", "Assign fonts that include the required glyphs. Alignment stays unchanged unless you opt in. Digit conversion is opt-in per label.");
                    UnityEditor.Editor.CreateCachedEditor(LocalizationWorkspace.Profile, null, ref profileEditor);
                    profileEditor.OnInspectorGUI();
                }
                using (new EditorGUILayout.VerticalScope(card))
                {
                    Heading("Next steps", "1. Scan a scene or prefab folder.\n2. Review and connect selected rows.\n3. Export CSV, translate, preview the import.\n4. Review script-generated text in Code audit.");
                    if (GUILayout.Button("Open bulk setup", GUILayout.Height(26))) tab = 1;
                }
            }
            EditorGUILayout.EndScrollView();
        }
        private void Metric(string label, string value)
        {
            using (new EditorGUILayout.VerticalScope(card))
            { GUILayout.Label(label, EditorStyles.miniBoldLabel); GUILayout.Label(value, new GUIStyle(EditorStyles.boldLabel) { fontSize = 23 }, GUILayout.Height(30)); }
        }
        private void Bulk()
        {
            using (new EditorGUILayout.VerticalScope(card))
            {
                Heading("02  Scan, review, connect", "Scans include inactive objects. Empty text, numbers and input fields require review. Existing bindings are preserved.");
                scope = EditorGUILayout.Popup("Scan scope", scope, new[] { "Loaded scenes", "Selected scene objects", "Asset folder" });
                if (scope == 2)
                {
                    folder = EditorGUILayout.TextField("Folder", folder);
                    using (new EditorGUILayout.HorizontalScope())
                    { prefabs = EditorGUILayout.ToggleLeft("Prefabs", prefabs, GUILayout.Width(100)); scenes = EditorGUILayout.ToggleLeft("Scenes", scenes); }
                }
                if (Primary("Scan texts"))
                {
                    rows = scope == 2 ? LocalizationScanner.ScanAssets(folder, scenes, prefabs) : LocalizationScanner.ScanLoaded(scope == 1);
                    page = 0; notice = rows.Count + " texts found. Review selection before applying.";
                }
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                search = GUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(130));
                if (GUILayout.Button("Select ready", EditorStyles.toolbarButton)) rows.ForEach(x => x.selected = x.status == "Ready");
                if (GUILayout.Button("Clear", EditorStyles.toolbarButton)) rows.ForEach(x => x.selected = false);
                if (GUILayout.Button("Share identical text keys", EditorStyles.toolbarButton))
                    foreach (var group in rows.Where(x => x.selected).GroupBy(x => x.text))
                    { string key = group.First().key; foreach (var row in group) row.key = key; }
            }
            var filtered = rows.Where(x => Matches(x.text, x.key, x.hierarchy, x.status)).ToList();
            Pagination(filtered.Count);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var row in filtered.Skip(page * PageSize).Take(PageSize))
                using (new EditorGUILayout.VerticalScope(card))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(row.status == "Connected" || row.status == "Excluded"))
                            row.selected = EditorGUILayout.Toggle(row.selected, GUILayout.Width(20));
                        GUILayout.Label(row.status, EditorStyles.miniBoldLabel, GUILayout.Width(155));
                        GUILayout.Label(new GUIContent(row.hierarchy, row.assetPath + "\n" + row.hierarchy), EditorStyles.miniLabel);
                        if (row.target && GUILayout.Button("Locate", GUILayout.Width(55))) { Selection.activeObject = row.target; EditorGUIUtility.PingObject(row.target); }
                    }
                    EditorGUILayout.SelectableLabel(row.text, wrap, GUILayout.Height(32));
                    using (new EditorGUI.DisabledScope(row.status == "Connected")) row.key = EditorGUILayout.TextField("Translation key", row.key);
                }
            EditorGUILayout.EndScrollView();
            using (new EditorGUILayout.VerticalScope(card))
            {
                alignment = (LabelAlignment)EditorGUILayout.EnumPopup("Alignment for new labels", alignment);
                GUILayout.Label("Loaded scenes: Undo + manual save. Saved prefab / closed-scene edits: file backups in Library/AvrinLocalizationBackups.", EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!rows.Any(x => x.selected)))
                        if (Primary("Connect selected (" + rows.Count(x => x.selected) + ")"))
                            notice = LocalizationScanner.Apply(rows, alignment) + " rows processed. Save your loaded scenes when ready.";
                    if (GUILayout.Button("Exclude selected", GUILayout.Height(30))) Exclude();
                }
                using (new EditorGUI.DisabledScope(!rows.Any(x => x.selected)))
                    if (GUILayout.Button("Attach auto translation for script-written text", GUILayout.Height(27)))
                        notice = LocalizationScanner.Apply(rows, alignment, autoOnly: true) + " text watchers attached. Registered Persian strings written with .text / SetText will be translated automatically.";
                GUILayout.Label("For empty/dynamic labels, select their review rows and attach auto translation. Add script phrases in Translations or Code audit.", EditorStyles.wordWrappedMiniLabel);
            }
        }
        private void Exclude()
        {
            notice = LocalizationScanner.Apply(rows, alignment, true) + " texts excluded. Save any changed loaded scenes.";
        }
        private void Translations()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (Primary("Export CSV"))
                {
                    string path = EditorUtility.SaveFilePanel("Export translations", "", "translations.csv", "csv");
                    if (path.Length > 0) { TranslationExchange.Export(path); notice = "UTF-8 CSV exported. Keep Key, Id, fa, Smart and SourceHash unchanged."; }
                }
                if (GUILayout.Button("Preview CSV import", GUILayout.Height(30)))
                {
                    string path = EditorUtility.OpenFilePanel("Import translations", "", "csv");
                    if (path.Length > 0) import = TranslationExchange.Preview(File.ReadAllText(path));
                }
                if (GUILayout.Button("Save tables", GUILayout.Height(30))) AssetDatabase.SaveAssets();
            }
            if (import != null)
            {
                using (new EditorGUILayout.VerticalScope(card))
                {
                    GUILayout.Label("Import preview: " + import.changes.Count + " changes / " + import.errors.Count + " errors", EditorStyles.boldLabel);
                    foreach (var error in import.errors.Take(4)) EditorGUILayout.HelpBox(error, MessageType.Error);
                    foreach (var change in import.changes.Take(5)) GUILayout.Label(change.key + " [" + change.language + "]  " + change.before + "  →  " + change.after, wrap);
                    if (import.changes.Count > 5) GUILayout.Label("Preview shows first 5 changes. Export the report to inspect all rows.", EditorStyles.miniLabel);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Full review report"))
                        {
                            string path = EditorUtility.SaveFilePanel("Import report", "", "import-review.txt", "txt");
                            if (path.Length > 0) File.WriteAllLines(path, import.errors.Concat(import.changes.Select(x => x.key + " [" + x.language + "]\nBEFORE: " + x.before + "\nAFTER: " + x.after)));
                        }
                        using (new EditorGUI.DisabledScope(import.errors.Count > 0 || import.changes.Count == 0))
                            if (GUILayout.Button("Apply reviewed import")) { TranslationExchange.Apply(import); notice = "Translations imported."; import = null; }
                        if (GUILayout.Button("Dismiss")) import = null;
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                search = GUILayout.TextField(search, EditorStyles.toolbarSearchField);
                language = EditorGUILayout.Popup(language, LanguageCatalog.Names.Skip(1).ToArray(), GUILayout.Width(180));
                onlyMissing = GUILayout.Toggle(onlyMissing, "Missing only", EditorStyles.toolbarButton, GUILayout.Width(100));
            }
            string code = LocalizationWorkspace.Codes[language + 1];
            var entries = LocalizationWorkspace.Collection.SharedData.Entries.Where(x => Matches(x.Key, LocalizationWorkspace.Value(x.Key, "fa")) &&
                (!onlyMissing || string.IsNullOrWhiteSpace(LocalizationWorkspace.Value(x.Key, code)))).ToList();
            Pagination(entries.Count);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var entry in entries.Skip(page * PageSize).Take(PageSize))
                using (new EditorGUILayout.VerticalScope(card))
                {
                    GUILayout.Label(entry.Key, EditorStyles.boldLabel);
                    string fa = LocalizationWorkspace.Value(entry.Key, "fa");
                    bool smart = LocalizationWorkspace.Table("fa").GetEntry(entry.Id)?.IsSmart ?? false;
                    EditorGUI.BeginChangeCheck();
                    string newSource = EditorGUILayout.DelayedTextField("Persian source", fa);
                    bool newSmart = EditorGUILayout.Toggle("Smart parameters", smart);
                    if (EditorGUI.EndChangeCheck())
                    {
                        LocalizationWorkspace.SetValue(entry.Key, "fa", newSource, newSmart);
                        foreach (string translated in LocalizationWorkspace.Codes.Where(x => x != "fa"))
                            if (LocalizationWorkspace.Table(translated).GetEntry(entry.Key) != null)
                                LocalizationWorkspace.SetValue(entry.Key, translated, LocalizationWorkspace.Value(entry.Key, translated), newSmart);
                    }
                    string old = LocalizationWorkspace.Value(entry.Key, code);
                    string value = EditorGUILayout.TextArea(old, GUILayout.MinHeight(38));
                    if (value != old) LocalizationWorkspace.SetValue(entry.Key, code, value, newSmart);
                    if (TranslationReviewState.Get().NeedsReview(entry.Key, code))
                    {
                        EditorGUILayout.HelpBox("Translation needs review against the current Persian source.", MessageType.Warning);
                        if (GUILayout.Button("Mark translation reviewed", GUILayout.Width(180))) TranslationReviewState.Get().MarkReviewed(entry.Key, code);
                    }
                    if (GUILayout.Button("Preview on selected text", GUILayout.Width(175)))
                    {
                        var text = Selection.activeGameObject ? Selection.activeGameObject.GetComponent<TMP_Text>() : null;
                        if (text) LocalizationTextPreview.Open(text, string.IsNullOrEmpty(value) ? fa : value, code);
                        else notice = "Select a TMP text in the Hierarchy to preview with its font and style.";
                    }
                }
            EditorGUILayout.EndScrollView();
            using (new EditorGUILayout.VerticalScope(card))
            {
                GUILayout.Label("Add a source entry", EditorStyles.boldLabel);
                newKey = EditorGUILayout.TextField("Key", newKey);
                source = EditorGUILayout.TextField("Persian source", source);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newKey) || string.IsNullOrWhiteSpace(source)))
                    if (GUILayout.Button("Add key"))
                    {
                        if (LocalizationWorkspace.Collection.SharedData.GetEntry(newKey) != null) notice = "This key already exists.";
                        else { LocalizationWorkspace.SetValue(newKey, "fa", source); AssetDatabase.SaveAssets(); newKey = source = ""; }
                    }
            }
        }
        private void Audit()
        {
            Heading("Script-generated text", "Keep using .text and SetText. Register source phrases here, translate them, and enable auto translation on their UI labels. User names and chat should be excluded.");
            scriptFolder = EditorGUILayout.TextField("Script folder", scriptFolder);
            if (Primary("Scan C# assignments"))
            {
                findings.Clear();
                if (!AssetDatabase.IsValidFolder(scriptFolder)) throw new ArgumentException("Choose a valid Assets folder.");
                foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { scriptFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var lines = File.ReadAllLines(path);
                    for (int i = 0; i < lines.Length; i++)
                        if (System.Text.RegularExpressions.Regex.IsMatch(lines[i], @"\.text\s*=|\.SetText\s*\(")) findings.Add(path + ":" + (i + 1) + "  " + lines[i].Trim());
                }
                notice = findings.Count + " possible text assignments found.";
            }
            if (GUILayout.Button("Find Persian source phrases in code", GUILayout.Height(28)))
            {
                if (!AssetDatabase.IsValidFolder(scriptFolder)) throw new ArgumentException("Choose a valid Assets folder.");
                scriptPhrases = AssetDatabase.FindAssets("t:MonoScript", new[] { scriptFolder })
                    .Select(AssetDatabase.GUIDToAssetPath).SelectMany(path => ScriptSourceExtractor.Extract(File.ReadAllText(path)))
                    .Where(value => value.Any(c => c >= '\u0600' && c <= '\u06ff')).Distinct().ToList();
                notice = scriptPhrases.Count + " source phrases found. Review below, then add them to the translation table.";
            }
            if (scriptPhrases.Count > 0)
            {
                using (new EditorGUILayout.VerticalScope(card))
                {
                    GUILayout.Label(scriptPhrases.Count + " source phrases ready for review", EditorStyles.boldLabel);
                    GUILayout.Label("Static assignments, simple ternaries and numbered SetText templates are supported. Concatenated/interpolated sentences need a numeric template entered in Translations.", EditorStyles.wordWrappedMiniLabel);
                    if (GUILayout.Button("Add reviewed phrases to translation table"))
                    {
                        int count = 0;
                        foreach (string phrase in scriptPhrases)
                        {
                            if (LocalizationWorkspace.Table("fa").Values.Any(x => x.Value == phrase)) continue;
                            LocalizationWorkspace.SetValue("code." + LocalizationWorkspace.SourceHash(phrase).ToLowerInvariant(), "fa", phrase);
                            count++;
                        }
                        AssetDatabase.SaveAssets(); notice = count + " new phrases registered. Complete English and Arabic in Translations / CSV.";
                    }
                }
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (string phrase in scriptPhrases)
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.SelectableLabel(phrase, wrap, GUILayout.MinHeight(28));
                    if (GUILayout.Button("Remove", GUILayout.Width(65))) { scriptPhrases.Remove(phrase); GUIUtility.ExitGUI(); }
                }
            foreach (string item in findings)
                if (GUILayout.Button(item, EditorStyles.wordWrappedLabel))
                {
                    int colon = item.IndexOf(':');
                    string path = item.Substring(0, colon);
                    int end = item.IndexOf("  ", colon, StringComparison.Ordinal);
                    AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<MonoScript>(path), int.Parse(item.Substring(colon + 1, end - colon - 1)));
                }
            EditorGUILayout.EndScrollView();
        }
        private void Guide()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUILayout.VerticalScope(card))
            {
                Heading("A repeatable workflow", "SETUP → SCAN → REVIEW → CONNECT → TRANSLATE → VERIFY");
                GUILayout.Label("• Start with a small panel, then scan the rest of your scenes and prefabs.\n\n• Scan prefab source folders first. Prefab instances inherit the connected labels.\n\n• Preserve alignment is the default. Choose FollowLanguage only for texts that should switch sides.\n\n• Use Localized Layout only on explicitly chosen rows or directional icons.\n\n• Identical Persian text can share a key, but check that its meaning is identical.\n\n• CSV blank cells preserve existing translations. Clear a translation in the table editor when intentional.\n\n• CSV source fingerprints reject translations based on outdated Persian text.\n\n• For named parameters enable Smart on the Unity String Table entry, then call label.SetKey(key, new { score = 120 }).\n\n• Use LanguageButton.SelectLanguage from a UI Button event, or Localization.SetLanguage(\"en\") in code.\n\n• Open the package README for migration, backup and testing details.", wrap);
                if (GUILayout.Button("Locate package guide")) EditorUtility.RevealInFinder(Path.GetFullPath("Packages/com.avrin.localization/README.md"));
            }
            EditorGUILayout.EndScrollView();
        }
        private bool Matches(params string[] values) => string.IsNullOrEmpty(search) || values.Any(x => (x ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
        private void Pagination(int count)
        {
            int pages = Math.Max(1, (count + PageSize - 1) / PageSize);
            page = Mathf.Clamp(page, 0, pages - 1);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(count + " results", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(page == 0)) if (GUILayout.Button("‹", GUILayout.Width(30))) page--;
                GUILayout.Label((page + 1) + " / " + pages, GUILayout.Width(65));
                using (new EditorGUI.DisabledScope(page >= pages - 1)) if (GUILayout.Button("›", GUILayout.Width(30))) page++;
            }
        }
    }
}
