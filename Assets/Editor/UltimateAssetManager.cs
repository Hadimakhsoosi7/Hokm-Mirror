#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UltimateAssetTools
{
    internal enum AssetKind { Other, Texture, Material, Model, Audio, Prefab, ScriptableObject }

    [Serializable]
    internal class AssetNode
    {
        public string path;
        public long size;
        public bool root, ignored;
        public AssetKind kind;
        public List<string> uses = new List<string>();
    }

    [Serializable]
    internal class CacheFile { public List<AssetNode> nodes = new List<AssetNode>(); }

    /// <summary>Bi-directional dependency cache, persisted in Library so it survives domain reloads.</summary>
    internal static class DepCache
    {
        const string CachePath = "Library/UltimateAssetManagerCache.json";
        const string FreshKey = "UAM.CacheFresh";
        static readonly List<string> Empty = new List<string>();
        static readonly Regex GuidRegex = new Regex("guid: ([0-9a-f]{32})", RegexOptions.Compiled);
        static readonly string[] IgnoredFolders = { "/Editor/", "/Editor Default Resources/", "/Plugins/", "/Gizmos/", "/Packages/" };
        static readonly HashSet<string> IgnoredExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".cs", ".dll", ".asmdef", ".asmref", ".rsp", ".shader", ".cginc", ".hlsl", ".glslinc", ".compute", ".raytrace",
            ".so", ".a", ".aar", ".jar", ".java", ".kt", ".c", ".cpp", ".h", ".m", ".mm", ".bundle"
        };

        static bool loaded;
        static HashSet<string> customScenes;
        static HashSet<string> unusedSet = new HashSet<string>();

        public static Dictionary<string, AssetNode> Map { get; private set; } = new Dictionary<string, AssetNode>();
        public static Dictionary<string, List<string>> UsedBy { get; private set; } = new Dictionary<string, List<string>>();
        public static List<AssetNode> Unused { get; private set; } = new List<AssetNode>();
        public static long UnusedSize { get; private set; }
        public static int Version { get; private set; }
        public static bool HasData { get; private set; }
        public static bool IsStale { get; private set; }

        static string ProjectKey => "UAM." + Application.dataPath + ".";

        public static bool IgnoredAsRoots
        {
            get => EditorPrefs.GetBool(ProjectKey + "IgnoredAsRoots", true);
            set => EditorPrefs.SetBool(ProjectKey + "IgnoredAsRoots", value);
        }

        public static HashSet<string> CustomScenes => customScenes ??= new HashSet<string>(
            EditorPrefs.GetString(ProjectKey + "CustomScenes", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));

        public static void SaveCustomScenes() => EditorPrefs.SetString(ProjectKey + "CustomScenes", string.Join(";", CustomScenes));

        public static bool IsIgnored(string path) =>
            IgnoredExtensions.Contains(Path.GetExtension(path)) ||
            Path.GetFileName(path).Equals("link.xml", StringComparison.OrdinalIgnoreCase) ||
            IgnoredFolders.Any(f => path.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0);

        public static bool IsUnused(string path) => unusedSet.Contains(path);
        public static int RefCount(string path) => UsedBy.TryGetValue(path, out var list) ? list.Count : 0;
        public static List<string> UsedByOf(string path) => UsedBy.TryGetValue(path, out var list) ? list : Empty;
        public static long SizeOf(IEnumerable<string> paths) => paths.Sum(p => Map.TryGetValue(p, out var n) ? n.size : 0L);

        public static void MarkStale()
        {
            IsStale = true;
            SessionState.SetBool(FreshKey, false);
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            if (!File.Exists(CachePath)) return;
            try
            {
                Rebuild(JsonUtility.FromJson<CacheFile>(File.ReadAllText(CachePath)).nodes);
                IsStale = !SessionState.GetBool(FreshKey, false);
            }
            catch (Exception e) { Debug.LogWarning("[UltimateAssetManager] Could not load cache: " + e.Message); }
        }

        public static bool Scan()
        {
            try
            {
                var paths = AssetDatabase.GetAllAssetPaths()
                    .Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(p)).ToArray();
                var roots = CollectRoots();
                bool ignoredAsRoots = IgnoredAsRoots;
                var nodes = new List<AssetNode>(paths.Length);

                for (int i = 0; i < paths.Length; i++)
                {
                    string path = paths[i];
                    if (i % 25 == 0 && EditorUtility.DisplayCancelableProgressBar("Scanning Dependencies", path, (float)i / paths.Length))
                        return false;

                    var info = new FileInfo(path);
                    if (!info.Exists) continue;
                    bool ignored = IsIgnored(path);
                    nodes.Add(new AssetNode
                    {
                        path = path,
                        size = info.Length,
                        ignored = ignored,
                        root = roots.Contains(path) || (ignored && ignoredAsRoots) || IsContentRoot(path),
                        kind = Classify(path),
                        uses = AssetDatabase.GetDependencies(path, false).Where(d => d != path).ToList()
                    });
                }

                Rebuild(nodes);
                File.WriteAllText(CachePath, JsonUtility.ToJson(new CacheFile { nodes = nodes }));
                IsStale = false;
                SessionState.SetBool(FreshKey, true);
                loaded = true;
                EditorApplication.RepaintProjectWindow();
                return true;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        public static void RemoveFromUnused(ICollection<string> paths)
        {
            var set = new HashSet<string>(paths);
            Unused.RemoveAll(n => set.Contains(n.path));
            unusedSet.ExceptWith(set);
            UnusedSize = Unused.Sum(n => n.size);
            Version++;
        }

        static bool IsContentRoot(string path) =>
            path.IndexOf("/Resources/", StringComparison.OrdinalIgnoreCase) >= 0 ||
            path.IndexOf("/StreamingAssets/", StringComparison.OrdinalIgnoreCase) >= 0;

        static HashSet<string> CollectRoots()
        {
            var roots = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            roots.UnionWith(CustomScenes.Select(AssetDatabase.GUIDToAssetPath));
            foreach (string bundle in AssetDatabase.GetAllAssetBundleNames())
                roots.UnionWith(AssetDatabase.GetAssetPathsFromAssetBundle(bundle));

            // Assets wired through project settings (XR loaders, render pipelines, input actions...) are live too.
            foreach (string name in EditorBuildSettings.GetConfigObjectNames())
                if (EditorBuildSettings.TryGetConfigObject(name, out Object config) && config != null)
                    roots.Add(AssetDatabase.GetAssetPath(config));

            foreach (string file in Directory.GetFiles("ProjectSettings", "*.asset"))
            {
                // EditorBuildSettings also lists disabled scenes; enabled ones are handled above.
                if (Path.GetFileName(file) == "EditorBuildSettings.asset") continue;
                foreach (Match match in GuidRegex.Matches(File.ReadAllText(file)))
                    roots.Add(AssetDatabase.GUIDToAssetPath(match.Groups[1].Value));
            }
            return roots;
        }

        static AssetKind Classify(string path)
        {
            Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            if (type == null) return AssetKind.Other;
            if (typeof(Texture).IsAssignableFrom(type)) return AssetKind.Texture;
            if (typeof(Material).IsAssignableFrom(type)) return AssetKind.Material;
            if (typeof(AudioClip).IsAssignableFrom(type)) return AssetKind.Audio;
            if (typeof(Mesh).IsAssignableFrom(type)) return AssetKind.Model;
            if (typeof(GameObject).IsAssignableFrom(type))
                return path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ? AssetKind.Prefab : AssetKind.Model;
            return typeof(ScriptableObject).IsAssignableFrom(type) ? AssetKind.ScriptableObject : AssetKind.Other;
        }

        static void Rebuild(List<AssetNode> nodes)
        {
            var map = new Dictionary<string, AssetNode>(nodes.Count);
            var usedBy = new Dictionary<string, List<string>>(nodes.Count);
            foreach (AssetNode node in nodes)
            {
                map[node.path] = node;
                foreach (string dep in node.uses)
                {
                    if (!usedBy.TryGetValue(dep, out var list)) usedBy[dep] = list = new List<string>();
                    list.Add(node.path);
                }
            }

            var reachable = new HashSet<string>();
            var stack = new Stack<AssetNode>(nodes.Where(n => n.root));
            foreach (AssetNode node in stack) reachable.Add(node.path);
            while (stack.Count > 0)
                foreach (string dep in stack.Pop().uses)
                    if (map.TryGetValue(dep, out var next) && reachable.Add(dep))
                        stack.Push(next);

            Map = map;
            UsedBy = usedBy;
            Unused = nodes.Where(n => !n.ignored && !reachable.Contains(n.path)).ToList();
            unusedSet = new HashSet<string>(Unused.Select(n => n.path));
            UnusedSize = Unused.Sum(n => n.size);
            HasData = true;
            Version++;
        }
    }

    internal class CacheInvalidator : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Any(p => !p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)))
                DepCache.MarkStale();
        }
    }

    [InitializeOnLoad]
    internal static class ProjectBadges
    {
        const string PrefKey = "UAM.ProjectBadges";
        static GUIStyle style;

        static ProjectBadges() => Apply();

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, false);
            set
            {
                EditorPrefs.SetBool(PrefKey, value);
                Apply();
                EditorApplication.RepaintProjectWindow();
            }
        }

        static void Apply()
        {
            EditorApplication.projectWindowItemOnGUI -= OnItem;
            if (Enabled) EditorApplication.projectWindowItemOnGUI += OnItem;
        }

        static void OnItem(string guid, Rect rect)
        {
            if (Event.current.type != EventType.Repaint || rect.height > 20f) return;
            DepCache.EnsureLoaded();
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!DepCache.Map.ContainsKey(path)) return;

            style ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
            style.normal.textColor = DepCache.IsUnused(path) ? new Color(0.95f, 0.45f, 0.35f, 0.9f) : new Color(0.6f, 0.6f, 0.6f, 0.75f);
            GUI.Label(new Rect(rect.xMax - 44f, rect.y, 40f, rect.height), DepCache.RefCount(path).ToString(), style);
        }
    }

    internal static class RefWalker
    {
        public static void Visit(SerializedObject so, Action<SerializedProperty> onReference)
        {
            SerializedProperty it = so.GetIterator();
            bool enter = true;
            while (it.Next(enter))
            {
                enter = it.propertyType == SerializedPropertyType.Generic || it.propertyType == SerializedPropertyType.ManagedReference;
                if (it.propertyType == SerializedPropertyType.ObjectReference) onReference(it);
            }
        }

        public static IEnumerable<Component> Components(GameObject root) =>
            root.GetComponentsInChildren<Component>(true).Where(c => c != null && !(c is Transform));
    }

    internal class ReplaceReport
    {
        public string summary;
        public readonly List<string> issues = new List<string>();
    }

    internal class ReferenceReplacer
    {
        readonly Object oldAsset, newAsset;
        readonly string oldPath;
        readonly bool oldIsMain;
        readonly Object[] newObjects;

        ReferenceReplacer(Object oldObject, Object newObject)
        {
            oldAsset = oldObject;
            newAsset = newObject;
            oldPath = AssetDatabase.GetAssetPath(oldObject);
            oldIsMain = AssetDatabase.IsMainAsset(oldObject);
            newObjects = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(newObject)).Where(o => o != null).ToArray();
        }

        public static ReplaceReport Run(Object oldObject, Object newObject)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Replace References", "Exit Play Mode first.", "OK");
                return null;
            }
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() ? new ReferenceReplacer(oldObject, newObject).Execute() : null;
        }

        ReplaceReport Execute()
        {
            var report = new ReplaceReport();
            var referencers = DepCache.UsedByOf(oldPath).ToList();
            var targets = referencers.Where(IsSupported).ToList();
            report.issues.AddRange(referencers.Where(p => !IsSupported(p)).Select(p => "Not a Material/Prefab/Scene, skipped: " + p));

            int changedRefs = 0, changedFiles = 0;
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    string path = targets[i];
                    if (EditorUtility.DisplayCancelableProgressBar("Replacing References", path, (float)i / targets.Count))
                    {
                        report.issues.Add("Cancelled before processing the remaining files.");
                        break;
                    }
                    try
                    {
                        int count = Patch(path);
                        changedRefs += count;
                        if (count > 0) changedFiles++;
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        report.issues.Add("Failed: " + path + " (" + e.Message + ")");
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }

            report.issues.AddRange(targets.Where(p => AssetDatabase.GetDependencies(p, false).Contains(oldPath))
                .Select(p => "Still references Old Asset: " + p));
            report.summary = $"Replaced {changedRefs} reference(s) in {changedFiles} file(s). Issues: {report.issues.Count}.";
            return report;
        }

        static bool IsSupported(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".mat" || ext == ".prefab" || ext == ".unity";
        }

        int Patch(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".mat": return PatchMaterial(path);
                case ".prefab": return PatchPrefab(path);
                default: return PatchScene(path);
            }
        }

        int PatchMaterial(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            int count = material != null ? PatchObject(material) : 0;
            if (count > 0) EditorUtility.SetDirty(material);
            return count;
        }

        int PatchPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int count = RefWalker.Components(root).Sum(PatchObject);
                if (count > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                return count;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        int PatchScene(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool wasLoaded = scene.isLoaded;
            if (!wasLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int count = scene.GetRootGameObjects().SelectMany(RefWalker.Components).Sum(PatchObject);
                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                return count;
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        int PatchObject(Object target)
        {
            bool isInstance = PrefabUtility.IsPartOfPrefabInstance(target);
            int count = 0;
            var so = new SerializedObject(target);
            RefWalker.Visit(so, property =>
            {
                // Inherited values belong to the source prefab; rewriting them here would only add overrides.
                if (isInstance && !property.prefabOverride) return;
                Object replacement = Resolve(property.objectReferenceValue);
                if (replacement == null) return;
                property.objectReferenceValue = replacement;
                count++;
            });
            if (count > 0) so.ApplyModifiedPropertiesWithoutUndo();
            return count;
        }

        Object Resolve(Object value)
        {
            if (value == null) return null;
            if (value == oldAsset) return newAsset;
            if (!oldIsMain || AssetDatabase.GetAssetPath(value) != oldPath) return null;

            // Sub-assets (FBX meshes, sprites): match by type and name, or by type when unambiguous.
            var candidates = newObjects.Where(o => o.GetType() == value.GetType()).ToList();
            return candidates.FirstOrDefault(o => o.name == value.name) ?? (candidates.Count == 1 ? candidates[0] : null);
        }
    }

    [Serializable]
    internal class QuarantineItem
    {
        public string id, originalPath, fileName, date;
        public long size;
    }

    [Serializable]
    internal class QuarantineManifest { public List<QuarantineItem> items = new List<QuarantineItem>(); }

    internal static class Quarantine
    {
        public const string Root = "Assets/_AssetQuarantine~";
        const string ManifestPath = Root + "/manifest.json";
        static QuarantineManifest manifest;

        public static List<QuarantineItem> Items
        {
            get
            {
                if (manifest == null) Load();
                return manifest.items;
            }
        }

        static void Load()
        {
            manifest = new QuarantineManifest();
            if (!File.Exists(ManifestPath)) return;
            try { manifest = JsonUtility.FromJson<QuarantineManifest>(File.ReadAllText(ManifestPath)) ?? manifest; }
            catch (Exception e) { Debug.LogError("[UltimateAssetManager] Invalid quarantine manifest: " + e.Message); }
        }

        static void Save()
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(ManifestPath, JsonUtility.ToJson(manifest, true));
        }

        static string ItemFolder(QuarantineItem item) => Root + "/" + item.id;
        static string StoredPath(QuarantineItem item) => ItemFolder(item) + "/" + item.fileName;

        static void MoveWithMeta(string source, string destination)
        {
            File.Move(source, destination);
            if (!File.Exists(source + ".meta")) return;
            try { File.Move(source + ".meta", destination + ".meta"); }
            catch
            {
                File.Move(destination, source);
                throw;
            }
        }

        public static List<string> Add(IList<string> paths)
        {
            var moved = new List<string>();
            _ = Items;
            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string path = paths[i];
                    if (EditorUtility.DisplayCancelableProgressBar("Quarantining Assets", path, (float)i / paths.Count)) break;
                    if (!File.Exists(path)) continue;

                    var item = new QuarantineItem
                    {
                        id = Guid.NewGuid().ToString("N"),
                        originalPath = path,
                        fileName = Path.GetFileName(path),
                        date = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                        size = new FileInfo(path).Length
                    };
                    try
                    {
                        Directory.CreateDirectory(ItemFolder(item));
                        MoveWithMeta(path, StoredPath(item));
                        manifest.items.Add(item);
                        moved.Add(path);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"[UltimateAssetManager] Could not quarantine {path}: {e.Message}");
                        if (Directory.Exists(ItemFolder(item))) Directory.Delete(ItemFolder(item), true);
                    }
                }
            }
            finally
            {
                Save();
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
            }
            return moved;
        }

        public static int Restore(IList<QuarantineItem> items)
        {
            int restored = 0;
            var blocked = new List<string>();
            try
            {
                foreach (QuarantineItem item in items.ToList())
                {
                    if (File.Exists(item.originalPath))
                    {
                        blocked.Add(item.originalPath);
                        continue;
                    }
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(item.originalPath));
                        MoveWithMeta(StoredPath(item), item.originalPath);
                        Directory.Delete(ItemFolder(item), true);
                        Items.Remove(item);
                        restored++;
                    }
                    catch (Exception e) { Debug.LogError($"[UltimateAssetManager] Could not restore {item.originalPath}: {e.Message}"); }
                }
            }
            finally
            {
                Save();
                AssetDatabase.Refresh();
            }
            if (blocked.Count > 0)
                EditorUtility.DisplayDialog("Restore Blocked", $"{blocked.Count} file(s) already exist at their original path and were kept in quarantine:\n{blocked[0]}", "OK");
            return restored;
        }

        public static void Purge(IList<QuarantineItem> items)
        {
            foreach (QuarantineItem item in items.ToList())
            {
                try
                {
                    if (Directory.Exists(ItemFolder(item))) Directory.Delete(ItemFolder(item), true);
                    Items.Remove(item);
                }
                catch (Exception e) { Debug.LogError($"[UltimateAssetManager] Could not delete {item.originalPath}: {e.Message}"); }
            }
            Save();
        }
    }

    public class UltimateAssetManager : EditorWindow, ISerializationCallbackReceiver
    {
        [Serializable]
        class Pager
        {
            public int page;
            public Vector2 scroll;
        }

        class SceneRow { public string path, guid; public bool inBuild; }
        class SceneHit { public GameObject gameObject; public string label; }
        class DuplicateGroup { public long size; public string hash; public List<string> paths; public long Wasted => size * (paths.Count - 1); }

        const int PageSize = 100;
        const int GroupPageSize = 25;
        static readonly string[] Tabs = { "Unused Assets", "References", "Duplicates", "Quarantine & Folders" };
        static readonly string[] KindLabels = { "All", "Texture", "Material", "Mesh/Model", "Audio", "Prefab", "ScriptableObject" };
        static readonly string[] SortLabels = { "Size Descending", "Name", "Type" };
        static GUIStyle rowLabel, sizeLabel;

        [SerializeField] int tab;
        [SerializeField] string search = "";
        [SerializeField] int kindFilter, sortMode;
        [SerializeField] bool showRootOptions;
        [SerializeField] List<string> serializedSelection = new List<string>();
        [SerializeField] Pager unusedPager = new Pager(), usesPager = new Pager(), usedByPager = new Pager(), hitsPager = new Pager();
        [SerializeField] Pager duplicatesPager = new Pager(), issuesPager = new Pager(), quarantinePager = new Pager(), foldersPager = new Pager();
        [SerializeField] Vector2 sceneScroll;
        [SerializeField] Object refTarget;
        [SerializeField] bool autoSync = true;
        [SerializeField] Object replaceOld, replaceNew;

        HashSet<string> selected = new HashSet<string>();
        List<AssetNode> filtered = new List<AssetNode>();
        List<SceneRow> sceneRows;
        List<string> refUses = new List<string>(), refUsedBy = new List<string>();
        List<SceneHit> sceneHits = new List<SceneHit>();
        List<DuplicateGroup> duplicates = new List<DuplicateGroup>();
        List<string> emptyFolders = new List<string>();
        ReplaceReport replaceReport;
        string refPath;
        int seenVersion = -1, refVersion = -1;
        bool filterDirty = true, duplicatesScanned, foldersScanned;
        readonly GUIContent rowContent = new GUIContent();

        [MenuItem("Tools/Ultimate Asset Manager")]
        static void Open() => GetWindow<UltimateAssetManager>("Asset Manager").minSize = new Vector2(620f, 460f);

        public void OnBeforeSerialize() => serializedSelection = selected.ToList();
        public void OnAfterDeserialize() => selected = new HashSet<string>(serializedSelection);

        void OnEnable() => DepCache.EnsureLoaded();

        void OnSelectionChange()
        {
            if (!autoSync || Selection.activeObject == null || !EditorUtility.IsPersistent(Selection.activeObject)) return;
            SetRefTarget(Selection.activeObject);
            Repaint();
        }

        void SetRefTarget(Object target)
        {
            if (refTarget == target) return;
            refTarget = target;
            sceneHits.Clear();
        }

        void Defer(Action action)
        {
            // Dialogs, scene loads and progress bars break IMGUI layout when run inside OnGUI.
            EditorApplication.delayCall += () =>
            {
                action();
                if (this != null) Repaint();
            };
        }

        void OnGUI()
        {
            rowLabel ??= new GUIStyle(EditorStyles.label) { wordWrap = false, clipping = TextClipping.Clip, fixedHeight = 18f };
            sizeLabel ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };

            using (new EditorGUIUtility.IconSizeScope(new Vector2(16f, 16f)))
            {
                if (Event.current.type == EventType.Layout)
                {
                    if (filterDirty || seenVersion != DepCache.Version) RecomputeFilter();
                    SyncRefLists();
                }

                tab = GUILayout.Toolbar(tab, Tabs, GUILayout.Height(24f));
                DrawStatusBar();
                switch (tab)
                {
                    case 0: DrawUnusedTab(); break;
                    case 1: DrawReferencesTab(); break;
                    case 2: DrawDuplicatesTab(); break;
                    default: DrawQuarantineTab(); break;
                }
            }
        }

        void DrawStatusBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Scan Project", EditorStyles.toolbarButton, GUILayout.Width(90f))) Defer(() => DepCache.Scan());
                GUILayout.Label(DepCache.HasData ? DepCache.Map.Count + " assets indexed" : "Not scanned yet", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                bool badges = GUILayout.Toggle(ProjectBadges.Enabled, "Project Badges", EditorStyles.toolbarButton, GUILayout.Width(100f));
                if (badges != ProjectBadges.Enabled) ProjectBadges.Enabled = badges;
            }
            if (DepCache.HasData && DepCache.IsStale)
                EditorGUILayout.HelpBox("Assets or root options changed since the last scan. Rescan before acting on these results.", MessageType.Warning);
        }

        void DrawPaged<T>(IList<T> items, Pager pager, Action<T> drawRow, int pageSize = PageSize, float maxHeight = 0f)
        {
            int pages = Mathf.Max(1, Mathf.CeilToInt(items.Count / (float)pageSize));
            pager.page = Mathf.Clamp(pager.page, 0, pages - 1);

            pager.scroll = maxHeight > 0f
                ? EditorGUILayout.BeginScrollView(pager.scroll, GUILayout.MaxHeight(maxHeight))
                : EditorGUILayout.BeginScrollView(pager.scroll);
            int end = Mathf.Min(items.Count, (pager.page + 1) * pageSize);
            for (int i = pager.page * pageSize; i < end; i++) drawRow(items[i]);
            EditorGUILayout.EndScrollView();

            if (pages <= 1) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                int page = pager.page;
                using (new EditorGUI.DisabledScope(page == 0))
                {
                    if (GUILayout.Button("<<", EditorStyles.miniButtonLeft, GUILayout.Width(30f))) page = 0;
                    if (GUILayout.Button("<", EditorStyles.miniButtonMid, GUILayout.Width(30f))) page--;
                }
                GUILayout.Label($"{pager.page + 1} / {pages}", EditorStyles.miniLabel);
                using (new EditorGUI.DisabledScope(page >= pages - 1))
                {
                    if (GUILayout.Button(">", EditorStyles.miniButtonMid, GUILayout.Width(30f))) page++;
                    if (GUILayout.Button(">>", EditorStyles.miniButtonRight, GUILayout.Width(30f))) page = pages - 1;
                }
                GUILayout.FlexibleSpace();
                if (page != pager.page)
                {
                    pager.page = page;
                    pager.scroll = Vector2.zero;
                }
            }
        }

        void DrawAssetLabel(string path)
        {
            rowContent.image = AssetDatabase.GetCachedIcon(path);
            rowContent.text = Path.GetFileName(path);
            rowContent.tooltip = path;
            GUILayout.Label(rowContent, rowLabel, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
        }

        void DrawPathRow(string path)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawAssetLabel(path);
                DrawPingButton(path);
                if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(46f)))
                    Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(path);
            }
        }

        static void DrawPingButton(string path)
        {
            if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(38f)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
        }

        // ---------- Tab 1: Unused Assets ----------

        void RecomputeFilter()
        {
            if (seenVersion != DepCache.Version) selected.RemoveWhere(p => !DepCache.IsUnused(p));
            filterDirty = false;
            seenVersion = DepCache.Version;

            IEnumerable<AssetNode> query = DepCache.Unused;
            if (kindFilter > 0) query = query.Where(n => n.kind == (AssetKind)kindFilter);
            if (!string.IsNullOrEmpty(search))
                query = query.Where(n => Path.GetFileName(n.path).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);

            switch (sortMode)
            {
                case 0: query = query.OrderByDescending(n => n.size); break;
                case 1: query = query.OrderBy(n => Path.GetFileName(n.path), StringComparer.OrdinalIgnoreCase); break;
                default: query = query.OrderBy(n => n.kind).ThenBy(n => Path.GetFileName(n.path), StringComparer.OrdinalIgnoreCase); break;
            }
            filtered = query.ToList();
        }

        void DrawUnusedTab()
        {
            DrawRootOptions();
            if (!DepCache.HasData)
            {
                EditorGUILayout.HelpBox("Run Scan Project to find unused assets.", MessageType.Info);
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                DrawStat("Total Unused", DepCache.Unused.Count.ToString());
                DrawStat("Redundant Size", EditorUtility.FormatBytes(DepCache.UnusedSize));
                DrawStat("Selected", $"{selected.Count} ({EditorUtility.FormatBytes(DepCache.SizeOf(selected))})");
            }

            EditorGUI.BeginChangeCheck();
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
                kindFilter = EditorGUILayout.Popup(kindFilter, KindLabels, GUILayout.Width(130f));
                sortMode = EditorGUILayout.Popup(sortMode, SortLabels, GUILayout.Width(120f));
            }
            if (EditorGUI.EndChangeCheck())
            {
                filterDirty = true;
                unusedPager.page = 0;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"{filtered.Count} shown", EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Select All", EditorStyles.miniButtonLeft, GUILayout.Width(80f))) selected.UnionWith(filtered.Select(n => n.path));
                if (GUILayout.Button("Select None", EditorStyles.miniButtonRight, GUILayout.Width(80f))) selected.Clear();
            }
            DrawPaged(filtered, unusedPager, DrawUnusedRow);
        }

        static void DrawStat(string title, string value)
        {
            using (new EditorGUILayout.VerticalScope())
            {
                GUILayout.Label(title, EditorStyles.miniLabel);
                GUILayout.Label(value, EditorStyles.boldLabel);
            }
        }

        void DrawUnusedRow(AssetNode node)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool wasSelected = selected.Contains(node.path);
                if (GUILayout.Toggle(wasSelected, GUIContent.none, GUILayout.Width(18f)) != wasSelected)
                {
                    if (wasSelected) selected.Remove(node.path);
                    else selected.Add(node.path);
                }
                DrawAssetLabel(node.path);
                GUILayout.Label(EditorUtility.FormatBytes(node.size), sizeLabel, GUILayout.Width(72f));
                DrawPingButton(node.path);
            }
        }

        void DrawRootOptions()
        {
            showRootOptions = EditorGUILayout.Foldout(showRootOptions, "Root Options", true);
            if (!showRootOptions) return;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                bool ignoredAsRoots = DepCache.IgnoredAsRoots;
                bool newValue = EditorGUILayout.ToggleLeft("Assets in ignored paths keep their dependencies alive (safer)", ignoredAsRoots);
                if (newValue != ignoredAsRoots)
                {
                    DepCache.IgnoredAsRoots = newValue;
                    DepCache.MarkStale();
                }

                if (sceneRows == null) RefreshSceneRows();
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Root Scenes", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Refresh", EditorStyles.miniButton, GUILayout.Width(60f))) RefreshSceneRows();
                }

                sceneScroll = EditorGUILayout.BeginScrollView(sceneScroll, GUILayout.MaxHeight(120f));
                foreach (SceneRow row in sceneRows) DrawSceneRow(row);
                EditorGUILayout.EndScrollView();
            }
        }

        static void DrawSceneRow(SceneRow row)
        {
            using (new EditorGUI.DisabledScope(row.inBuild))
            {
                bool wasChecked = row.inBuild || DepCache.CustomScenes.Contains(row.guid);
                bool isChecked = EditorGUILayout.ToggleLeft(row.path + (row.inBuild ? "  (Build Settings)" : ""), wasChecked);
                if (isChecked == wasChecked) return;
                if (isChecked) DepCache.CustomScenes.Add(row.guid);
                else DepCache.CustomScenes.Remove(row.guid);
                DepCache.SaveCustomScenes();
                DepCache.MarkStale();
            }
        }

        void RefreshSceneRows()
        {
            var build = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
            sceneRows = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Select(guid => new SceneRow { guid = guid, path = AssetDatabase.GUIDToAssetPath(guid) })
                .OrderBy(r => r.path, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (SceneRow row in sceneRows) row.inBuild = build.Contains(row.path);
        }

        // ---------- Tab 2: References ----------

        void SyncRefLists()
        {
            string path = refTarget != null ? AssetDatabase.GetAssetPath(refTarget) : null;
            if (path == refPath && refVersion == DepCache.Version) return;
            refPath = path;
            refVersion = DepCache.Version;
            usesPager.page = usedByPager.page = 0;

            if (string.IsNullOrEmpty(path))
            {
                refUses = new List<string>();
                refUsedBy = new List<string>();
                return;
            }
            refUses = (DepCache.Map.TryGetValue(path, out var node)
                ? node.uses
                : AssetDatabase.GetDependencies(path, false).Where(d => d != path)).OrderBy(p => p).ToList();
            refUsedBy = DepCache.UsedByOf(path).OrderBy(p => p).ToList();
        }

        void DrawReferencesTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Object picked = EditorGUILayout.ObjectField("Asset", refTarget, typeof(Object), false);
                if (picked != refTarget) SetRefTarget(picked);
                autoSync = GUILayout.Toggle(autoSync, "Sync Selection", EditorStyles.miniButton, GUILayout.Width(100f));
            }

            float panelWidth = (position.width - 14f) * 0.5f;
            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true)))
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(panelWidth)))
                {
                    GUILayout.Label($"Uses ({refUses.Count})", EditorStyles.boldLabel);
                    DrawPaged(refUses, usesPager, DrawPathRow);
                }
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(panelWidth)))
                {
                    GUILayout.Label(DepCache.HasData ? $"Used By ({refUsedBy.Count})" : "Used By (scan required)", EditorStyles.boldLabel);
                    DrawPaged(refUsedBy, usedByPager, DrawPathRow);
                }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Height(190f)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"In Open Scenes ({sceneHits.Count})", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(refTarget == null))
                        if (GUILayout.Button("Search Open Scenes", GUILayout.Width(140f))) Defer(SearchOpenScenes);
                }
                DrawPaged(sceneHits, hitsPager, DrawSceneHit);
            }
        }

        void DrawSceneHit(SceneHit hit)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(hit.gameObject != null ? hit.label : "(destroyed)", rowLabel, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
                using (new EditorGUI.DisabledScope(hit.gameObject == null))
                {
                    if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(38f))) EditorGUIUtility.PingObject(hit.gameObject);
                    if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(46f))) Selection.activeGameObject = hit.gameObject;
                }
            }
        }

        void SearchOpenScenes()
        {
            sceneHits.Clear();
            hitsPager.page = 0;
            if (refTarget == null) return;
            string path = AssetDatabase.GetAssetPath(refTarget);

            try
            {
                for (int s = 0; s < SceneManager.sceneCount; s++)
                {
                    Scene scene = SceneManager.GetSceneAt(s);
                    if (!scene.isLoaded) continue;
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("Searching Open Scenes", scene.name + "/" + root.name, (float)s / SceneManager.sceneCount))
                            return;
                        CollectPrefabHits(root, path);
                        CollectComponentHits(root, path);
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        void CollectPrefabHits(GameObject root, string path)
        {
            foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = transform.gameObject;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == path)
                    sceneHits.Add(new SceneHit { gameObject = go, label = go.name + "  (Prefab Instance)" });
            }
        }

        void CollectComponentHits(GameObject root, string path)
        {
            foreach (Component component in RefWalker.Components(root))
            {
                RefWalker.Visit(new SerializedObject(component), property =>
                {
                    Object value = property.objectReferenceValue;
                    if (value != null && AssetDatabase.GetAssetPath(value) == path)
                        sceneHits.Add(new SceneHit { gameObject = component.gameObject, label = $"{component.gameObject.name}  ({component.GetType().Name}.{property.displayName})" });
                });
            }
        }

        // ---------- Tab 3: Duplicates & Replace ----------

        void DrawDuplicatesTab()
        {
            DrawReplaceTool();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Scan Duplicates", GUILayout.Width(130f))) Defer(ScanDuplicates);
                if (duplicatesScanned)
                    GUILayout.Label($"{duplicates.Count} group(s), {EditorUtility.FormatBytes(duplicates.Sum(g => g.Wasted))} wasted", EditorStyles.miniLabel);
            }
            DrawPaged(duplicates, duplicatesPager, DrawDuplicateGroup, GroupPageSize);
        }

        void DrawReplaceTool()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Replace References", EditorStyles.boldLabel);
                replaceOld = EditorGUILayout.ObjectField("Old Asset", replaceOld, typeof(Object), false);
                replaceNew = EditorGUILayout.ObjectField("New Asset", replaceNew, typeof(Object), false);

                bool bothSet = replaceOld != null && replaceNew != null;
                bool valid = bothSet && replaceOld != replaceNew && replaceOld.GetType() == replaceNew.GetType();
                if (bothSet && !valid) EditorGUILayout.HelpBox("Old and New must be different assets of the same type.", MessageType.Error);
                using (new EditorGUI.DisabledScope(!valid))
                    if (GUILayout.Button("Replace All References")) Defer(RunReplace);

                if (replaceReport == null) return;
                GUILayout.Label(replaceReport.summary, EditorStyles.wordWrappedMiniLabel);
                if (replaceReport.issues.Count > 0)
                    DrawPaged(replaceReport.issues, issuesPager, issue => GUILayout.Label(issue, EditorStyles.miniLabel), PageSize, 90f);
            }
        }

        void RunReplace()
        {
            if (replaceOld == null || replaceNew == null) return;
            if (!EditorUtility.DisplayDialog("Replace References",
                    $"Replace every reference to\n{replaceOld.name}\nwith\n{replaceNew.name}\n\nin Materials, Prefabs and Scenes? This cannot be undone.", "Replace", "Cancel"))
                return;
            if ((!DepCache.HasData || DepCache.IsStale) && !DepCache.Scan()) return;

            issuesPager.page = 0;
            replaceReport = ReferenceReplacer.Run(replaceOld, replaceNew);
        }

        void DrawDuplicateGroup(DuplicateGroup group)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label($"{group.paths.Count} copies, {EditorUtility.FormatBytes(group.size)} each  (MD5 {group.hash.Substring(0, 8)})", EditorStyles.miniBoldLabel);
                foreach (string path in group.paths)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        rowContent.image = AssetDatabase.GetCachedIcon(path);
                        rowContent.text = path;
                        rowContent.tooltip = path;
                        GUILayout.Label(rowContent, rowLabel, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
                        DrawPingButton(path);
                        if (GUILayout.Button("Old", EditorStyles.miniButtonLeft, GUILayout.Width(36f))) replaceOld = AssetDatabase.LoadMainAssetAtPath(path);
                        if (GUILayout.Button("New", EditorStyles.miniButtonRight, GUILayout.Width(36f))) replaceNew = AssetDatabase.LoadMainAssetAtPath(path);
                    }
                }
            }
        }

        void ScanDuplicates()
        {
            var sizeGroups = AssetDatabase.GetAllAssetPaths()
                .Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(p) && !DepCache.IsIgnored(p) && File.Exists(p))
                .GroupBy(p => new FileInfo(p).Length)
                .Where(g => g.Key > 0 && g.Count() > 1)
                .ToList();

            int total = sizeGroups.Sum(g => g.Count()), done = 0;
            var result = new List<DuplicateGroup>();
            try
            {
                using (MD5 md5 = MD5.Create())
                {
                    foreach (var sizeGroup in sizeGroups)
                    {
                        var byHash = new Dictionary<string, List<string>>();
                        foreach (string path in sizeGroup)
                        {
                            if (EditorUtility.DisplayCancelableProgressBar("Hashing Candidates", path, (float)done++ / total)) return;
                            string hash;
                            using (FileStream stream = File.OpenRead(path)) hash = BitConverter.ToString(md5.ComputeHash(stream)).Replace("-", "");
                            if (!byHash.TryGetValue(hash, out var list)) byHash[hash] = list = new List<string>();
                            list.Add(path);
                        }
                        result.AddRange(byHash.Where(pair => pair.Value.Count > 1)
                            .Select(pair => new DuplicateGroup { size = sizeGroup.Key, hash = pair.Key, paths = pair.Value }));
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            duplicates = result.OrderByDescending(g => g.Wasted).ToList();
            duplicatesScanned = true;
            duplicatesPager.page = 0;
        }

        // ---------- Tab 4: Quarantine & Empty Folders ----------

        void DrawQuarantineTab()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label($"Selected Unused Assets: {selected.Count}", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                using (new EditorGUI.DisabledScope(selected.Count == 0))
                {
                    if (GUILayout.Button("Export Backup (.unitypackage)")) Defer(ExportBackup);
                    if (GUILayout.Button("Move to Quarantine")) Defer(QuarantineSelected);
                }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.ExpandHeight(true)))
            {
                var items = Quarantine.Items;
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"Quarantined ({items.Count}, {EditorUtility.FormatBytes(items.Sum(i => i.size))})", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(items.Count == 0))
                    {
                        if (GUILayout.Button("Restore All", EditorStyles.miniButtonLeft, GUILayout.Width(80f))) Defer(() => Quarantine.Restore(Quarantine.Items));
                        if (GUILayout.Button("Delete All", EditorStyles.miniButtonRight, GUILayout.Width(80f))) Defer(() => PurgeWithConfirm(Quarantine.Items));
                    }
                }
                DrawPaged(items, quarantinePager, DrawQuarantineRow);
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"Empty Folders ({emptyFolders.Count})", EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Scan", EditorStyles.miniButtonLeft, GUILayout.Width(60f))) RefreshEmptyFolders();
                    using (new EditorGUI.DisabledScope(emptyFolders.Count == 0))
                        if (GUILayout.Button("Delete All", EditorStyles.miniButtonRight, GUILayout.Width(80f))) Defer(DeleteEmptyFolders);
                }
                if (foldersScanned) DrawPaged(emptyFolders, foldersPager, DrawFolderRow, PageSize, 130f);
            }
        }

        void DrawQuarantineRow(QuarantineItem item)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(new GUIContent(item.originalPath, $"Quarantined {item.date}"), rowLabel, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
                GUILayout.Label(EditorUtility.FormatBytes(item.size), sizeLabel, GUILayout.Width(72f));
                if (GUILayout.Button("Restore", EditorStyles.miniButtonLeft, GUILayout.Width(56f))) Defer(() => Quarantine.Restore(new[] { item }));
                if (GUILayout.Button("Delete", EditorStyles.miniButtonRight, GUILayout.Width(50f))) Defer(() => PurgeWithConfirm(new[] { item }));
            }
        }

        void DrawFolderRow(string folder)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(folder, rowLabel, GUILayout.MinWidth(60f), GUILayout.ExpandWidth(true));
                DrawPingButton(folder);
            }
        }

        static void PurgeWithConfirm(IList<QuarantineItem> items)
        {
            if (EditorUtility.DisplayDialog("Delete Permanently", $"Permanently delete {items.Count} quarantined file(s)? This cannot be undone.", "Delete", "Cancel"))
                Quarantine.Purge(items);
        }

        void ExportBackup()
        {
            string file = EditorUtility.SaveFilePanel("Export Backup", "", "UnusedAssetsBackup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"), "unitypackage");
            if (string.IsNullOrEmpty(file)) return;
            AssetDatabase.ExportPackage(selected.Where(File.Exists).ToArray(), file, ExportPackageOptions.Default);
            ShowNotification(new GUIContent("Backup exported"));
        }

        void QuarantineSelected()
        {
            string warning = DepCache.IsStale ? "\n\nWarning: the scan is out of date, so some of these assets may now be in use." : "";
            if (!EditorUtility.DisplayDialog("Move to Quarantine", $"Move {selected.Count} asset(s) and their .meta files to {Quarantine.Root}?{warning}", "Move", "Cancel"))
                return;

            List<string> moved = Quarantine.Add(selected.ToList());
            selected.ExceptWith(moved);
            DepCache.RemoveFromUnused(moved);
        }

        void RefreshEmptyFolders()
        {
            var found = new List<string>();
            CollectEmptyFolders("Assets", found);
            emptyFolders = found;
            foldersScanned = true;
            foldersPager.page = 0;
        }

        static bool CollectEmptyFolders(string directory, List<string> result)
        {
            string name = Path.GetFileName(directory);
            if (name.EndsWith("~", StringComparison.Ordinal) || name.StartsWith(".", StringComparison.Ordinal) ||
                (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                return false;

            bool isEmpty = true;
            foreach (string child in Directory.GetDirectories(directory))
                isEmpty &= CollectEmptyFolders(child.Replace('\\', '/'), result);
            isEmpty &= Directory.GetFiles(directory).All(f => f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase));

            if (isEmpty && directory != "Assets") result.Add(directory);
            return isEmpty;
        }

        void DeleteEmptyFolders()
        {
            RefreshEmptyFolders();
            if (emptyFolders.Count == 0 ||
                !EditorUtility.DisplayDialog("Delete Empty Folders", $"Delete {emptyFolders.Count} empty folder(s) and their .meta files?", "Delete", "Cancel"))
                return;

            // Children are listed before their parents, so each folder is empty when reached.
            foreach (string folder in emptyFolders)
            {
                if (AssetDatabase.IsValidFolder(folder) && AssetDatabase.DeleteAsset(folder)) continue;
                if (Directory.Exists(folder)) Directory.Delete(folder);
                if (File.Exists(folder + ".meta")) File.Delete(folder + ".meta");
            }
            AssetDatabase.Refresh();
            RefreshEmptyFolders();
        }
    }
}
#endif
