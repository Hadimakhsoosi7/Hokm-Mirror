using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hokmbaz.EditorBuilds
{
    internal sealed class AndroidBuildQueueWindow : EditorWindow
    {
        private const string Layout = "Assets/Editor/AndroidBuildQueue/AndroidBuildQueue.uxml";
        private AndroidQueueSettings settings;
        private string project;
        private string preferencesKey;
        private string[] branches = Array.Empty<string>();
        private DropdownField picker;
        private TextField storePassword;
        private TextField keyPassword;
        private readonly Dictionary<AndroidQueueEntry, AndroidQueueProgress> states = new();
        private readonly HashSet<AndroidQueueEntry> profilesOpen = new();
        private readonly ConcurrentQueue<AndroidQueueProgress> updates = new();
        private Task<AndroidQueueRun> run;
        private CancellationTokenSource stop;
        [NonSerialized] private AndroidQueueEntry[] queued;
        private double[] estimates;
        private int activeIndex = -1;
        private double queueStarted;
        private double branchStarted;
        private double nextProgressRefresh;
        private AndroidQueueRun lastRun;

        [MenuItem("Tools/Hokmbaz/Android Build Queue")]
        private static void Open()
        {
            var window = GetWindow<AndroidBuildQueueWindow>();
            window.titleContent = new GUIContent("Android Build Queue");
            window.minSize = new Vector2(640, 495);
        }

        public void CreateGUI()
        {
            project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            preferencesKey = "Hokmbaz.AndroidBuildQueue." + AndroidBuildQueueRunner.ProjectKey(project);
            string saved = EditorPrefs.GetString(preferencesKey, "");
            settings = string.IsNullOrEmpty(saved) ? new AndroidQueueSettings() :
                JsonUtility.FromJson<AndroidQueueSettings>(saved) ?? new AndroidQueueSettings();
            settings.entries ??= new List<AndroidQueueEntry>();
            if (!string.IsNullOrWhiteSpace(settings.destination))
            {
                foreach (var entry in settings.entries.Where(entry => string.IsNullOrWhiteSpace(entry.destination)))
                    entry.destination = Path.Combine(settings.destination, AndroidBuildQueueRunner.BranchOutputName(entry.reference));
                settings.destination = "";
                SaveSettings();
            }

            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Layout);
            if (tree == null)
            {
                rootVisualElement.Add(new HelpBox("The Android Build Queue layout could not be loaded.", HelpBoxMessageType.Error));
                return;
            }
            rootVisualElement.Clear();
            tree.CloneTree(rootVisualElement);

            storePassword = Find<TextField>("storePassword");
            keyPassword = Find<TextField>("keyPassword");
            storePassword.isPasswordField = true;
            keyPassword.isPasswordField = true;
            storePassword.RegisterValueChangedCallback(_ => RefreshActions());
            keyPassword.RegisterValueChangedCallback(_ => RefreshActions());
            WireField("keystore", settings.keystore, value => settings.keystore = value.Trim());
            WireField("alias", settings.alias, value => settings.alias = value.Trim());

            var samePassword = Find<Toggle>("samePassword");
            samePassword.SetValueWithoutNotify(settings.samePassword);
            samePassword.RegisterValueChangedCallback(evt =>
            {
                settings.samePassword = evt.newValue;
                if (evt.newValue)
                    keyPassword.SetValueWithoutNotify("");
                Show(keyPassword, !evt.newValue);
                SaveSettings();
                RefreshActions();
            });
            Show(keyPassword, !settings.samePassword);

            Find<Button>("browseKeystore").clicked += () =>
            {
                string folder = File.Exists(settings.keystore) ? Path.GetDirectoryName(settings.keystore) : project;
                string path = EditorUtility.OpenFilePanel("Select Android keystore", folder, "");
                if (!string.IsNullOrEmpty(path))
                    Find<TextField>("keystore").value = path;
            };
            Find<Button>("addBranch").clicked += AddBranch;
            Find<Button>("refreshBranches").clicked += RefreshBranches;
            Find<Button>("build").clicked += Start;
            Find<Button>("stop").clicked += RequestStop;
            Find<Button>("logs").clicked += () => Reveal(lastRun?.DiagnosticFolder);

            Show(Find<VisualElement>("report"), false);
            Show(Find<VisualElement>("liveProgress"), false);
            Find<Label>("notice").text = "Select the branches you want to build.";
            RefreshBranches();
            RebuildRows();
            EditorApplication.update -= ReadProgress;
            EditorApplication.update += ReadProgress;
        }

        private void OnDisable()
        {
            EditorApplication.update -= ReadProgress;
            stop?.Cancel();
            storePassword?.SetValueWithoutNotify("");
            keyPassword?.SetValueWithoutNotify("");
            storePassword = null;
            keyPassword = null;
        }

        private T Find<T>(string name) where T : VisualElement => rootVisualElement.Q<T>(name);

        private void WireField(string name, string initial, Action<string> assign)
        {
            var field = Find<TextField>(name);
            field.SetValueWithoutNotify(initial);
            field.RegisterValueChangedCallback(evt =>
            {
                assign(evt.newValue);
                SaveSettings();
                RefreshActions();
            });
        }

        private void SaveSettings() => EditorPrefs.SetString(preferencesKey, JsonUtility.ToJson(settings));

        private void RefreshBranches()
        {
            try
            {
                branches = AndroidBuildQueueRunner.Branches(project);
                Find<Label>("notice").text = branches.Length == 0 ? "No Git branches are available." : "Ready to configure the queue.";
            }
            catch (Exception exception)
            {
                branches = Array.Empty<string>();
                Find<Label>("notice").text = "Could not read Git branches. " + exception.Message;
            }
            RebuildPicker();
        }

        private void RebuildPicker()
        {
            var host = Find<VisualElement>("branchPicker");
            host.Clear();
            var choices = branches.Where(branch => settings.entries.All(entry => entry.reference != branch)).ToList();
            picker = new DropdownField(choices, choices.Count == 0 ? -1 : 0,
                AndroidBuildQueueRunner.DisplayBranch, AndroidBuildQueueRunner.DisplayBranch);
            picker.AddToClassList("branch-picker");
            host.Add(picker);
            RefreshActions();
        }

        private void AddBranch()
        {
            if (picker.index < 0)
                return;

            settings.entries.Add(new AndroidQueueEntry { reference = picker.value });
            SaveSettings();
            RebuildPicker();
            RebuildRows();
        }

        private void RebuildRows()
        {
            var host = Find<VisualElement>("rows");
            host.Clear();
            if (settings.entries.Count == 0)
            {
                host.Add(Label("Choose a branch above and select Add branch.", "muted"));
                return;
            }

            for (int i = 0; i < settings.entries.Count; i++)
            {
                int index = i;
                AndroidQueueEntry entry = settings.entries[i];
                states.TryGetValue(entry, out var status);

                var row = Element("row");
                var header = Element("horizontal");
                var enabled = new Toggle { value = entry.selected, tooltip = "Include this branch in the next build." };
                enabled.SetEnabled(run == null);
                enabled.RegisterValueChangedCallback(evt =>
                {
                    entry.selected = evt.newValue;
                    SaveSettings();
                    RefreshActions();
                });
                header.Add(enabled);

                string branch = AndroidBuildQueueRunner.DisplayBranch(entry.reference);
                var title = Label((i + 1) + ". " + branch, "row-name", "fill");
                title.tooltip = branch;
                header.Add(title);

                var state = Label(status?.State ?? "Ready", "state", StateClass(status?.State));
                header.Add(state);

                var format = new DropdownField(new List<string> { "APK", "AAB" }, entry.bundle ? 1 : 0);
                format.AddToClassList("format");
                format.SetEnabled(run == null);
                format.RegisterValueChangedCallback(evt =>
                {
                    entry.bundle = evt.newValue == "AAB";
                    SaveSettings();
                });
                header.Add(format);
                header.Add(ActionButton("Profile", "Choose an optional Build Profile asset path.", () =>
                {
                    if (!profilesOpen.Remove(entry))
                        profilesOpen.Add(entry);
                    RebuildRows();
                }, run == null));
                header.Add(ActionButton("↑", "Move branch up", () => Move(index, -1), run == null && index > 0));
                header.Add(ActionButton("↓", "Move branch down", () => Move(index, 1),
                    run == null && index < settings.entries.Count - 1));
                header.Add(ActionButton("Remove", "Remove this branch from the queue", () =>
                {
                    settings.entries.Remove(entry);
                    states.Remove(entry);
                    profilesOpen.Remove(entry);
                    SaveSettings();
                    RebuildPicker();
                    RebuildRows();
                }, run == null));
                row.Add(header);

                var location = Element("horizontal", "row-location");
                var destination = new TextField("Output folder")
                {
                    name = "branchDestination",
                    value = entry.destination,
                    tooltip = "Choose where this branch's signed package and report will be saved."
                };
                destination.AddToClassList("fill");
                destination.AddToClassList("settings-field");
                destination.SetEnabled(run == null);
                destination.RegisterValueChangedCallback(evt =>
                {
                    entry.destination = evt.newValue.Trim();
                    SaveSettings();
                    RefreshActions();
                });
                location.Add(destination);
                location.Add(ActionButton("Browse…", "Select an output folder for " + branch, () =>
                {
                    string start = Directory.Exists(entry.destination) ? entry.destination : project;
                    string folder = EditorUtility.OpenFolderPanel("Output folder for " + branch, start, "");
                    if (!string.IsNullOrEmpty(folder))
                        destination.value = folder;
                }, run == null));
                row.Add(location);

                if (profilesOpen.Contains(entry))
                {
                    var profile = new TextField("Build Profile asset") { value = entry.profile,
                        tooltip = "Optional. Use the branch-relative Assets/… .asset path." };
                    profile.AddToClassList("profile");
                    profile.SetEnabled(run == null);
                    profile.RegisterValueChangedCallback(evt =>
                    {
                        entry.profile = evt.newValue.Trim().Replace('\\', '/');
                        SaveSettings();
                    });
                    row.Add(profile);
                }

                if (status != null)
                {
                    var details = Element("horizontal");
                    details.Add(Label(status.Detail, "row-detail", "fill"));
                    if (File.Exists(status.Log))
                        details.Add(ActionButton("Log", "Reveal the Unity build log", () => Reveal(status.Log)));
                    if (status.OutputFolder != null)
                        details.Add(ActionButton("Output", "Reveal the build output folder", () => Reveal(status.OutputFolder)));
                    if (status.Report != null)
                        details.Add(ActionButton("Report", "Show the package report", () => ShowReport(branch, status)));
                    row.Add(details);
                }
                host.Add(row);
            }
        }

        private void Move(int index, int offset)
        {
            var entry = settings.entries[index];
            settings.entries.RemoveAt(index);
            settings.entries.Insert(index + offset, entry);
            SaveSettings();
            RebuildRows();
        }

        private void Start()
        {
            if (run != null)
                return;

            var notice = Find<Label>("notice");
            string blocker = StartBlocker();
            if (!string.IsNullOrEmpty(blocker))
            {
                notice.text = blocker;
                return;
            }

            try
            {
                var configuration = JsonUtility.FromJson<AndroidQueueSettings>(JsonUtility.ToJson(settings));
                queued = settings.entries.Where(entry => entry.selected).ToArray();
                estimates = new double[queued.Length];
                activeIndex = -1;
                queueStarted = EditorApplication.timeSinceStartup;
                nextProgressRefresh = 0;
                states.Clear();
                foreach (var entry in queued)
                    states[entry] = new AndroidQueueProgress { State = "Queued", Detail = "Waiting to start." };

                stop = new CancellationTokenSource();
                var token = stop.Token;
                string editor = EditorApplication.applicationPath;
                string store = storePassword.value;
                string key = settings.samePassword ? store : keyPassword.value;
                run = Task.Run(() => AndroidBuildQueueRunner.Execute(project, editor, configuration,
                    store, key, token, updates.Enqueue));
            }
            catch (Exception exception)
            {
                states.Clear();
                queued = null;
                stop?.Dispose();
                stop = null;
                notice.text = "Could not start the build queue. " + exception.Message;
                RebuildRows();
                RefreshActions();
                return;
            }
            lastRun = null;
            Show(Find<VisualElement>("report"), false);
            Show(Find<VisualElement>("liveProgress"), true);
            notice.text = "Checking the selected branches…";
            RefreshLiveProgress();
            RebuildRows();
            RefreshActions();
        }

        private void RequestStop()
        {
            stop?.Cancel();
            Find<Label>("notice").text = "Stop requested. Any staged outputs will be discarded.";
            RefreshActions();
        }

        private void ReadProgress()
        {
            if (run == null)
                return;

            bool changed = false;
            while (updates.TryDequeue(out var update))
            {
                states[queued[update.Index]] = update;
                if (update.EstimatedSeconds > 0)
                    estimates[update.Index] = update.EstimatedSeconds;
                if (update.State == "Preparing" && activeIndex != update.Index)
                {
                    activeIndex = update.Index;
                    branchStarted = EditorApplication.timeSinceStartup;
                }
                if (!stop.IsCancellationRequested)
                    Find<Label>("notice").text = AndroidBuildQueueRunner.DisplayBranch(queued[update.Index].reference) +
                        " • " + update.State;
                changed = true;
            }
            if (run.IsCompleted && updates.IsEmpty)
            {
                lastRun = run.Status == TaskStatus.RanToCompletion ? run.Result :
                    new AndroidQueueRun { Error = "The build queue ended unexpectedly." };
                foreach (var entry in queued.Where(entry => states[entry].State == "Queued"))
                    states[entry] = new AndroidQueueProgress { State = "Skipped", Detail = "The queue stopped before building this branch." };

                var notice = Find<Label>("notice");
                if (lastRun.Error != null)
                    notice.text = "Queue failed. " + lastRun.Error;
                else if (lastRun.Cancelled)
                    notice.text = "Queue stopped. No outputs were published.";
                else
                    notice.text = "Published " + queued.Length + " " + (queued.Length == 1 ? "build" : "builds") + ".";

                run = null;
                queued = null;
                estimates = null;
                stop.Dispose();
                stop = null;
                Show(Find<VisualElement>("liveProgress"), false);
                changed = true;
            }
            if (run != null && (changed || EditorApplication.timeSinceStartup >= nextProgressRefresh))
                RefreshLiveProgress();
            if (changed)
            {
                RebuildRows();
                RefreshActions();
            }
        }

        private void RefreshLiveProgress()
        {
            double now = EditorApplication.timeSinceStartup;
            nextProgressRefresh = now + 0.25;
            int completed = queued.Count(entry => states[entry].State is "Staged" or "Published");
            var queueBar = Find<ProgressBar>("queueProgress");
            queueBar.highValue = queued.Length;
            queueBar.value = completed;
            queueBar.title = completed + " / " + queued.Length + " branches built";

            var stageLabel = Find<Label>("currentStage");
            var branchBar = Find<ProgressBar>("branchProgress");
            var timing = Find<Label>("progressTiming");
            double elapsed = now - queueStarted;
            if (activeIndex < 0)
            {
                Show(branchBar, false);
                stageLabel.text = "Checking build requirements";
                timing.text = "Queue elapsed " + Duration(elapsed);
                return;
            }

            var entry = queued[activeIndex];
            var current = states[entry];
            double age = now - branchStarted;
            double estimate = estimates[activeIndex];
            bool staged = current.State is "Staged" or "Published";
            bool withinEstimate = estimate > age && !staged;
            stageLabel.text = AndroidBuildQueueRunner.DisplayBranch(entry.reference) + " • " + current.Detail;
            Show(branchBar, staged || estimate > 0);
            branchBar.highValue = 100;
            branchBar.value = staged ? 100f : estimate > 0 ? Mathf.Min(99f, (float)(age / estimate * 100)) : 0f;
            branchBar.title = staged ? "Build completed" : withinEstimate ?
                "About " + Duration(estimate - age) + " remaining" : estimate > 0 ?
                "Still working • Past the previous build time" : "Working • No previous timing for this build";

            double[] remaining = estimates.Skip(activeIndex + 1).ToArray();
            bool haveQueueEstimate = (withinEstimate || staged) && remaining.All(seconds => seconds > 0);
            timing.text = "Branch elapsed " + Duration(age) + "  •  Queue elapsed " + Duration(elapsed) +
                (haveQueueEstimate ? "  •  Queue ETA about " + Duration((staged ? 0 : estimate - age) + remaining.Sum()) : "") +
                (estimate <= 0 && !staged ? "  •  No previous timing for this build" : "");
        }

        private static string Duration(double seconds) =>
            TimeSpan.FromSeconds(Math.Max(0, seconds)).ToString(@"hh\:mm\:ss");

        private void RefreshActions()
        {
            bool running = run != null;
            int selected = settings.entries.Count(entry => entry.selected);
            Find<Label>("count").text = selected + " of " + settings.entries.Count + " selected";
            Find<VisualElement>("configuration").SetEnabled(!running);
            picker?.SetEnabled(!running && picker.choices.Count > 0);
            Find<Button>("addBranch").SetEnabled(!running && picker != null && picker.choices.Count > 0);
            Find<Button>("refreshBranches").SetEnabled(!running);
            var build = Find<Button>("build");
            build.text = running ? "Building…" : "Build selected";
            string missing = StartBlocker();
            build.tooltip = missing;
            build.SetEnabled(!running && missing.Length == 0);
            var stopButton = Find<Button>("stop");
            Show(stopButton, running);
            stopButton.SetEnabled(running && !stop.IsCancellationRequested);
            Show(Find<Button>("logs"), Directory.Exists(lastRun?.DiagnosticFolder));
        }

        private string StartBlocker()
        {
            if (!settings.entries.Any(entry => entry.selected))
                return "Select at least one branch.";
            var missingDestination = settings.entries.FirstOrDefault(entry =>
                entry.selected && string.IsNullOrWhiteSpace(entry.destination));
            if (missingDestination != null)
                return "Choose an output folder for " + AndroidBuildQueueRunner.DisplayBranch(missingDestination.reference) + ".";
            if (string.IsNullOrEmpty(storePassword.value))
                return "Enter the keystore password.";
            if (!settings.samePassword && string.IsNullOrEmpty(keyPassword.value))
                return "Enter the key password.";
            return "";
        }

        private void ShowReport(string branch, AndroidQueueProgress status)
        {
            var panel = Find<VisualElement>("report");
            panel.Clear();
            var header = Element("horizontal", "section-header");
            header.Add(Label(branch + " • Build report", "heading", "fill"));
            header.Add(ActionButton("Close", "Close the report", () => Show(panel, false)));
            panel.Add(header);

            var report = status.Report;
            panel.Add(Label(report.applicationId + " • " + report.versionName + " (" + report.versionCode + ")", "muted"));
            panel.Add(Label("SDK " + report.minSdk + " minimum • " + report.targetSdk + " target • " +
                report.unityWarnings + " Unity warnings", "muted"));
            if (report.inputHandlingWarning)
                panel.Add(Label("Active Input Handling is set to Both for this branch.", "state-stopped"));
            string size = "Package: " + AndroidBuildQueueRunner.FormatSize(report.bytes);
            if (report.previousBytes > 0 && report.bytes != report.previousBytes)
                size += " (" + (report.bytes > report.previousBytes ? "+" : "−") +
                    AndroidBuildQueueRunner.FormatSize(Math.Abs(report.bytes - report.previousBytes)) + " vs previous)";
            panel.Add(Label(size, "heading"));
            if (!string.IsNullOrEmpty(report.textureAssetSize))
                panel.Add(Label("Textures: " + report.textureAssetSize + " • " +
                    report.textureAssetPercent.ToString("0.#") + "% of uncompressed Unity user assets", "muted"));
            foreach (var group in report.packageSizeByCategory ?? Array.Empty<AndroidPackageSize>())
                panel.Add(Label(group.category + " • " + AndroidBuildQueueRunner.FormatSize(group.bytes), "muted"));

            string time = "Total time: " + Duration(report.buildSeconds);
            if (report.unityBuildSeconds > 0)
                time += " • Unity player build " + Duration(report.unityBuildSeconds);
            if (report.gradleSeconds > 0)
                time += " • Gradle " + Duration(report.gradleSeconds);
            panel.Add(Label(time, "heading"));
            foreach (var step in report.slowestUnitySteps ?? Array.Empty<AndroidBuildStep>())
                panel.Add(Label(step.description + " • " + Duration(step.duration / 1000d), "muted"));
            panel.Add(Label("Signing SHA-256: " + report.signerSha256, "muted"));
            var permissions = new Foldout { text = "Declared Android permissions (" + report.permissions.Length + ")", value = true };
            foreach (string permission in report.permissions)
            {
                bool added = report.permissionsAdded.Contains(permission);
                permissions.Add(Label(added ? "+ " + permission : permission, added ? "state-good" : "muted"));
            }
            foreach (string permission in report.permissionsRemoved)
                permissions.Add(Label("− " + permission, "state-stopped"));
            panel.Add(permissions);
            if (!string.IsNullOrEmpty(report.comparedTo) && report.comparedTo.Length >= 8)
                panel.Add(Label("Permission changes compared with " + report.comparedTo.Substring(0, 8), "muted"));

            if (status.OutputFolder != null)
                panel.Add(ActionButton("Reveal package", "Show the signed Android package in Explorer",
                    () => Reveal(Path.Combine(status.OutputFolder, report.artifact))));
            Show(panel, true);
            var scroll = panel.GetFirstAncestorOfType<ScrollView>();
            panel.schedule.Execute(() => scroll?.ScrollTo(panel));
        }

        private static Button ActionButton(string text, string tooltip, Action action, bool enabled = true)
        {
            var button = new Button(action) { text = text, tooltip = tooltip };
            button.SetEnabled(enabled);
            return button;
        }

        private static VisualElement Element(params string[] classes)
        {
            var element = new VisualElement();
            foreach (string className in classes)
                element.AddToClassList(className);
            return element;
        }

        private static Label Label(string value, params string[] classes)
        {
            var label = new Label(value);
            foreach (string className in classes)
                label.AddToClassList(className);
            return label;
        }

        private static string StateClass(string state) => state switch
        {
            "Checking" or "Preparing" or "Building" or "Signing" or "Inspecting" => "state-active",
            "Staged" or "Published" => "state-good",
            "Failed" => "state-error",
            "Discarded" or "Stopped" or "Skipped" => "state-stopped",
            _ => "muted"
        };

        private static void Show(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private static void Reveal(string path)
        {
            if (File.Exists(path) || Directory.Exists(path))
                EditorUtility.RevealInFinder(path);
        }
    }
}
