using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

namespace Hokmbaz.EditorBuilds
{
    [Serializable]
    internal sealed class AndroidQueueEntry
    {
        public string reference;
        public bool selected = true;
        public bool bundle;
        public string profile = "";
        public string destination = "";
    }

    [Serializable]
    internal sealed class AndroidQueueSettings
    {
        public List<AndroidQueueEntry> entries = new List<AndroidQueueEntry>();
        public string destination = "";
        public string keystore = "";
        public string alias = "";
        public bool samePassword = true;
    }

    internal sealed class AndroidQueueProgress
    {
        public int Index;
        public string State;
        public string Detail;
        public string Log;
        public string OutputFolder;
        public double EstimatedSeconds;
        public AndroidArtifactReport Report;
    }

    internal sealed class AndroidQueueRun
    {
        public string DiagnosticFolder;
        public string Error;
        public bool Cancelled;
    }

    internal static class AndroidBuildQueueRunner
    {
        private const string WorkerAsset = "Assets/Editor/AndroidBuildQueue/AndroidBuildQueueWorker.cs.txt";
        private const string WorkerCopy = "Assets/Editor/__HokmbazAndroidQueueWorker.cs";

        private sealed class Job
        {
            public AndroidQueueEntry Entry;
            public string Commit;
            public string Editor;
            public string Keystore;
            public string Alias;
            public string Destination;
            public string CurrentOutputFolder;
            public string TimingPath;
            public double EstimatedSeconds;
            public bool BothInputSystems;
        }

        public static string[] Branches(string project)
        {
            return Git(project, "for-each-ref", "--format=%(refname) %(symref)", "refs/heads", "refs/remotes")
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(line => line.EndsWith(" ", StringComparison.Ordinal) || !line.Contains(" "))
                .Select(line => line.TrimEnd()).ToArray();
        }

        public static string DisplayBranch(string reference)
        {
            if (string.IsNullOrEmpty(reference))
                return "No branches available";

            const string local = "refs/heads/";
            const string remote = "refs/remotes/";
            if (reference.StartsWith(local, StringComparison.Ordinal))
                return reference.Substring(local.Length);
            return reference.StartsWith(remote, StringComparison.Ordinal)
                ? reference.Substring(remote.Length) + " (remote)" : reference;
        }

        public static string ProjectKey(string path)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant())), 0, 8)
                    .Replace("-", "").ToLowerInvariant();
        }

        public static string BranchOutputName(string reference) =>
            "branch-" + SafeName(DisplayBranch(reference)) + "-" + ProjectKey(reference).Substring(0, 8);

        public static AndroidQueueRun Execute(string project, string editor, AndroidQueueSettings settings,
            string storePassword, string keyPassword, CancellationToken stop, Action<AndroidQueueProgress> progress)
        {
            var result = new AndroidQueueRun();
            string currentLog = null;
            var entries = settings.entries.Where(entry => entry.selected).ToArray();
            var jobs = new Job[entries.Length];
            var completed = new List<AndroidQueueProgress>();
            bool published = false;
            int index = -1;
            try
            {
                var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Hokmbaz", "AndroidBuildQueue", ProjectKey(project));

                string runId = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" +
                    Guid.NewGuid().ToString("N").Substring(0, 8);
                Directory.CreateDirectory(cache);
                using (var queueLock = new FileStream(Path.Combine(cache, "queue.lock"), FileMode.OpenOrCreate,
                           FileAccess.ReadWrite, FileShare.None))
                {
                    result.DiagnosticFolder = Path.Combine(cache, "Runs", runId);
                    Directory.CreateDirectory(result.DiagnosticFolder);
                    var destinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < entries.Length; i++)
                    {
                        stop.ThrowIfCancellationRequested();
                        index = i;
                        progress(Update(i, "Checking", "Checking the output folder, commit and signing settings."));
                        string destination = ValidateDestination(entries[i].destination, project, cache);
                        if (!destinations.Add(destination.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)))
                            throw new InvalidOperationException("Each selected branch needs a different output folder.");

                        jobs[i] = Preflight(project, editor, entries[i], settings);
                        var job = jobs[i];
                        job.Destination = destination;
                        // Keep the existing timing history for builds using the branch's original settings.
                        job.TimingPath = Path.Combine(cache, "Timings", ProjectKey(entries[i].reference + "|" +
                            entries[i].profile + "|" + entries[i].bundle + "|False") + ".txt");
                        job.EstimatedSeconds = ReadTiming(job.TimingPath);
                        if (job.EstimatedSeconds <= 0 && !entries[i].bundle &&
                            string.IsNullOrEmpty(entries[i].profile))
                            job.EstimatedSeconds = AndroidBuildTrace.PreviousDuration(Path.Combine(cache, "Runs"),
                                SafeName(DisplayBranch(entries[i].reference)), job.Commit);
                        string input = job.BothInputSystems ? " • Both input systems (Android warning)" : "";
                        var queued = Update(i, "Queued", job.Commit.Substring(0, 8) + input);
                        queued.EstimatedSeconds = job.EstimatedSeconds;
                        progress(queued);
                    }

                    index = -1;
                    string worker = File.ReadAllText(Path.Combine(project, WorkerAsset));
                    var proxyOverrides = UnavailableProxyOverrides();
                    for (int i = 0; i < jobs.Length; i++)
                    {
                        stop.ThrowIfCancellationRequested();
                        index = i;
                        var job = jobs[i];
                        string stage = Path.Combine(job.Destination, ".android-build-" + runId + "-" + (i + 1));
                        Directory.CreateDirectory(stage);
                        job.CurrentOutputFolder = stage;
                    }

                    for (int i = 0; i < jobs.Length; i++)
                    {
                        stop.ThrowIfCancellationRequested();
                        index = i;
                        var job = jobs[i];
                        string stage = job.CurrentOutputFolder;
                        string artifact = $"{i + 1:D2}-{SafeName(DisplayBranch(job.Entry.reference))}-{job.Commit.Substring(0, 8)}";
                        string extension = job.Entry.bundle ? ".aab" : ".apk";
                        string scratch = Path.Combine(stage, ".unity-" + (i + 1));
                        Directory.CreateDirectory(scratch);
                        string intermediate = Path.Combine(scratch, artifact + extension);
                        string output = Path.Combine(stage, artifact + extension);
                        currentLog = Path.Combine(result.DiagnosticFolder, artifact + ".log");
                        string marker = Path.Combine(result.DiagnosticFolder, artifact + ".result");
                        string checkout = Path.Combine(cache, "Checkouts", ProjectKey(job.Entry.reference + "|" + job.Entry.profile));
                        var timer = Stopwatch.StartNew();
                        progress(Update(i, "Preparing", "Preparing the isolated checkout.", currentLog));
                        PrepareCheckout(project, checkout, job.Commit);
                        stop.ThrowIfCancellationRequested();

                        string detail = job.BothInputSystems
                            ? "Unity batch build • Both input systems is reported as a warning." : "Unity batch build in progress.";
                        if (proxyOverrides.Count > 0)
                            detail += " Unreachable local proxy settings were skipped for this build.";
                        progress(Update(i, "Building", detail, currentLog));
                        int current = i;
                        using var trace = new AndroidBuildTrace(currentLog);
                        try
                        {
                            Build(job, checkout, worker, intermediate, currentLog, marker, proxyOverrides,
                                () => trace.Poll(stageName =>
                                    progress(Update(current, "Building", stageName, currentLog))));
                        }
                        finally
                        {
                            Git(checkout, "restore", "--worktree", "--", ".");
                        }
                        stop.ThrowIfCancellationRequested();

                        progress(Update(i, "Signing", "Signing with the release keystore.", currentLog));
                        AndroidArtifactReport.Sign(job.Editor, intermediate, output, job.Entry.bundle,
                            Path.GetFullPath(Path.Combine(checkout, job.Keystore)), job.Alias, storePassword, keyPassword);
                        Directory.Delete(scratch, true);
                        stop.ThrowIfCancellationRequested();

                        progress(Update(i, "Inspecting", "Reading the packaged manifest and verifying the signature.", currentLog));
                        var report = AndroidArtifactReport.Inspect(job.Editor, output, job.Entry.reference, job.Commit,
                            job.Entry.bundle, timer.Elapsed.TotalSeconds, File.ReadAllText(marker), currentLog);
                        report.unityBuildSeconds = (trace.Metrics?.duration ?? 0) / 1000d;
                        report.slowestUnitySteps = trace.Metrics?.steps?.OrderByDescending(step => step.duration).Take(4).ToArray();
                        report.gradleSeconds = trace.GradleSeconds;
                        report.textureAssetSize = trace.TextureAssetSize;
                        report.textureAssetPercent = trace.TextureAssetPercent;
                        report.inputHandlingWarning = job.BothInputSystems;
                        report.CompareWithPrevious(job.Destination);
                        File.WriteAllText(Path.Combine(stage, artifact + ".report.json"), JsonUtility.ToJson(report, true));
                        WriteTiming(job.TimingPath, timer.Elapsed.TotalSeconds);

                        var staged = Update(i, "Staged", FormatSize(report.bytes) + " • " + report.permissions.Length +
                            " permissions • " + TimeSpan.FromSeconds(report.buildSeconds).ToString(@"hh\:mm\:ss"), currentLog, report);
                        completed.Add(staged);
                        progress(staged);
                        currentLog = null;
                    }

                    stop.ThrowIfCancellationRequested();
                    for (int i = 0; i < jobs.Length; i++)
                    {
                        stop.ThrowIfCancellationRequested();
                        index = i;
                        var job = jobs[i];
                        string outputFolder = Path.Combine(job.Destination, "Android-" + runId);
                        Directory.Move(job.CurrentOutputFolder, outputFolder);
                        job.CurrentOutputFolder = outputFolder;
                    }
                    published = true;
                    foreach (var item in completed)
                    {
                        var status = Update(item.Index, "Published", item.Detail, item.Log, item.Report);
                        status.OutputFolder = jobs[item.Index].CurrentOutputFolder;
                        progress(status);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
                if (index >= 0 && completed.All(item => item.Index != index))
                    progress(Update(index, "Stopped", "Build queue stopped.", currentLog));
            }
            catch (Exception exception)
            {
                result.Error = Redact(exception.Message, storePassword, keyPassword);
                if (index >= 0)
                    progress(Update(index, "Failed", result.Error,
                        currentLog ?? completed.FirstOrDefault(item => item.Index == index)?.Log));
            }
            finally
            {
                if (!published)
                {
                    for (int i = 0; i < jobs.Length; i++)
                    {
                        string folder = jobs[i]?.CurrentOutputFolder;
                        if (folder == null)
                            continue;

                        var item = completed.FirstOrDefault(entry => entry.Index == i);
                        try
                        {
                            Directory.Delete(folder, true);
                            if (item != null && (index != i || result.Error == null))
                                progress(Update(i, "Discarded", "The queue did not complete successfully.", item.Log, item.Report));
                        }
                        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                        {
                            result.Error = (result.Error == null ? "" : result.Error + " ") +
                                "Could not roll back output at " + folder + ". " + exception.Message;
                            progress(Update(i, "Failed", "Could not roll back output at " + folder + ".", item?.Log));
                        }
                    }
                }
            }
            return result;
        }

        private static string ValidateDestination(string path, string project, string cache)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new InvalidOperationException("Choose an output folder for this branch.");

            string destination = Path.GetFullPath(Path.Combine(project, path));
            foreach (string part in new[] { "Assets", "Packages", "ProjectSettings" })
            {
                if (IsInside(destination, Path.Combine(project, part)))
                    throw new InvalidOperationException("Choose an output folder outside Assets, Packages and ProjectSettings.");
            }
            if (IsInside(destination, cache))
                throw new InvalidOperationException("Choose an output folder outside the build cache.");
            return destination;
        }

        private static Job Preflight(string project, string editor, AndroidQueueEntry entry, AndroidQueueSettings settings)
        {
            if (!entry.reference.StartsWith("refs/heads/", StringComparison.Ordinal) &&
                !entry.reference.StartsWith("refs/remotes/", StringComparison.Ordinal))
                throw new InvalidOperationException("Select a local branch or remote-tracking branch.");

            var commit = Git(project, "rev-parse", "--verify", entry.reference + "^{commit}").Trim();
            var editorVersion = ReadSetting(Git(project, "show", commit + ":ProjectSettings/ProjectVersion.txt"), "m_EditorVersion");
            string editorDirectory = Path.GetDirectoryName(editor);
            string installedVersion = FileVersionInfo.GetVersionInfo(editor).ProductVersion;
            if (!string.IsNullOrEmpty(editorVersion) &&
                !(installedVersion ?? "").StartsWith(editorVersion, StringComparison.Ordinal) &&
                !string.Equals(new DirectoryInfo(editorDirectory).Parent?.Name, editorVersion, StringComparison.Ordinal))
            {
                string hubRoot = new DirectoryInfo(editorDirectory).Parent?.Parent?.FullName;
                if (hubRoot == null)
                    throw new InvalidOperationException("Unity " + editorVersion + " is required for this branch.");
                editor = Path.Combine(hubRoot, editorVersion, "Editor", Path.GetFileName(editor));
            }

            if (!File.Exists(editor) || !Directory.Exists(AndroidArtifactReport.AndroidTools(editor)))
                throw new InvalidOperationException("Install Unity " + editorVersion + " with Android Build Support for this branch.");

            string player = Git(project, "show", commit + ":ProjectSettings/ProjectSettings.asset");
            string keystore = string.IsNullOrWhiteSpace(settings.keystore) ? ReadSetting(player, "AndroidKeystoreName") : settings.keystore.Trim();
            if (string.IsNullOrEmpty(keystore))
                throw new InvalidOperationException("Choose a signing keystore in the queue settings.");

            if (Path.IsPathRooted(keystore))
            {
                if (!File.Exists(keystore))
                    throw new InvalidOperationException("Signing keystore was not found. Use Browse to choose it.");
            }
            else
            {
                if (keystore.IndexOf(':') >= 0 || !IsInside(Path.GetFullPath(Path.Combine(project, keystore)), project))
                    throw new InvalidOperationException("Choose an absolute path for this signing keystore.");
                Git(project, "cat-file", "-e", commit + ":" + keystore.Replace('\\', '/'));
            }

            string alias = string.IsNullOrWhiteSpace(settings.alias) ? ReadSetting(player, "AndroidKeyaliasName") : settings.alias.Trim();
            if (string.IsNullOrWhiteSpace(alias))
                throw new InvalidOperationException("Enter a key alias in the queue settings.");

            if (!string.IsNullOrEmpty(entry.profile))
            {
                if (!entry.profile.StartsWith("Assets/", StringComparison.Ordinal) ||
                    !entry.profile.EndsWith(".asset", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The build profile must be an Assets/… .asset path.");
                Git(project, "cat-file", "-e", commit + ":" + entry.profile);
            }
            return new Job
            {
                Entry = entry, Commit = commit, Editor = editor, Keystore = keystore, Alias = alias,
                BothInputSystems = ReadSetting(player, "activeInputHandler") == "2"
            };
        }

        private static void PrepareCheckout(string project, string checkout, string commit)
        {
            if (!Directory.Exists(checkout))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(checkout));
                RunProcess("git", project, new[] { "-c", "core.longpaths=true", "clone", "--shared", "--no-checkout",
                    "--", project, checkout });
                Git(checkout, "config", "core.longpaths", "true");
            }
            else
            {
                if (!Directory.Exists(Path.Combine(checkout, ".git")) ||
                    !string.Equals(Path.GetFullPath(Git(checkout, "config", "--get", "remote.origin.url").Trim()),
                        Path.GetFullPath(project), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The managed checkout does not belong to this project: " + checkout);

                if (!string.IsNullOrWhiteSpace(Git(checkout, "status", "--porcelain", "--untracked-files=no")))
                    throw new InvalidOperationException("The managed checkout has tracked changes. Inspect it before retrying: " + checkout);
            }

            Git(checkout, "checkout", "--detach", commit);
        }

        private static void Build(Job job, string checkout, string worker, string output, string log, string marker,
            Dictionary<string, string> proxyOverrides, Action pollProgress)
        {
            string script = Path.Combine(checkout, WorkerCopy);
            Directory.CreateDirectory(Path.GetDirectoryName(script));
            if (!string.IsNullOrEmpty(Git(checkout, "ls-files", "--", WorkerCopy, WorkerCopy + ".meta").Trim()))
                throw new InvalidOperationException("The selected branch already uses the reserved batch worker path.");
            if (File.Exists(script))
            {
                if (!File.ReadAllText(script).StartsWith("// Hokmbaz Android Build Queue worker", StringComparison.Ordinal))
                    throw new InvalidOperationException("An unexpected file occupies the reserved batch worker path: " + script);
                File.Delete(script);
            }
            using (var file = new FileStream(script, FileMode.CreateNew))
            using (var writer = new StreamWriter(file))
                writer.Write(worker);
            try
            {
                var args = new List<string> { "-batchmode", "-nographics", "-quit", "-projectPath", checkout,
                    "-logFile", log, "-executeMethod", "Hokmbaz.BatchBuild.QueueWorker.Build",
                    "-hokmOutput", output, "-hokmResult", marker };
                if (string.IsNullOrEmpty(job.Entry.profile))
                    args.AddRange(new[] { "-buildTarget", "Android" });
                else
                    args.AddRange(new[] { "-activeBuildProfile", job.Entry.profile, "-hokmProfile", job.Entry.profile });
                try
                {
                    RunProcess(job.Editor, checkout, args, proxyOverrides, pollProgress);
                }
                catch (InvalidOperationException exception)
                {
                    string summary = SummarizeBuildFailure(log);
                    if (summary == null)
                        throw;
                    throw new InvalidOperationException(summary, exception);
                }
                if (!File.Exists(marker) || !File.Exists(output) || new FileInfo(output).Length == 0)
                    throw new InvalidOperationException("Unity exited without a complete Android package. Open the build log.");
            }
            finally
            {
                File.Delete(script);
                File.Delete(script + ".meta");
            }
        }

        private static double ReadTiming(string path)
        {
            try
            {
                if (File.Exists(path) && double.TryParse(File.ReadAllText(path), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double seconds) && seconds > 0 && !double.IsInfinity(seconds))
                    return seconds;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // A timing baseline is optional.
            }
            return 0;
        }

        private static void WriteTiming(string path, double seconds)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, seconds.ToString("0.0", CultureInfo.InvariantCulture));
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                // Saving an estimate must not affect the package.
            }
        }

        private static Dictionary<string, string> UnavailableProxyOverrides()
        {
            var overrides = new Dictionary<string, string>();
            var ports = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in new[] { "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "UPM_HTTP_PROXY", "UPM_HTTPS_PROXY" })
            {
                string value = Environment.GetEnvironmentVariable(name)?.Trim();
                if (string.IsNullOrEmpty(value))
                    continue;

                if (!value.Contains("://"))
                    value = "http://" + value;
                if (!Uri.TryCreate(value, UriKind.Absolute, out var proxy) || !proxy.IsLoopback || proxy.Port <= 0)
                    continue;

                if (!ports.TryGetValue(proxy.Authority, out bool reachable))
                {
                    try
                    {
                        using (var socket = new TcpClient())
                            reachable = socket.ConnectAsync(proxy.DnsSafeHost, proxy.Port).Wait(TimeSpan.FromMilliseconds(500));
                    }
                    catch (AggregateException exception) when (exception.InnerException is SocketException)
                    {
                        reachable = false;
                    }
                    ports.Add(proxy.Authority, reachable);
                }
                if (!reachable)
                    overrides.Add(name, null);
            }
            return overrides;
        }

        private static string SummarizeBuildFailure(string log)
        {
            if (!File.Exists(log))
                return null;

            var unavailableHosts = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            string packageError = null;
            string buildError = null;
            bool readNext = false;
            try
            {
                foreach (string raw in File.ReadLines(log))
                {
                    string line = raw.Trim();
                    if (Regex.IsMatch(line, @"\berror CS\d+:"))
                        return ShortDiagnostic(line);

                    var registry = Regex.Match(line, @"Cannot connect to '([a-z0-9.-]+)'", RegexOptions.IgnoreCase);
                    if (registry.Success)
                        unavailableHosts.Add(registry.Groups[1].Value);

                    if (line.Contains("Project has invalid dependencies"))
                        readNext = true;
                    else if (readNext && line.Length > 0)
                    {
                        packageError = ShortDiagnostic(line);
                        readNext = false;
                    }
                    if (buildError == null && (line.StartsWith("BuildFailedException:", StringComparison.Ordinal) ||
                        line.StartsWith("CommandInvokationFailure:", StringComparison.Ordinal)))
                        buildError = ShortDiagnostic(line);
                }
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }

            if (unavailableHosts.Count > 0 && packageError != null)
                return "Unity Package Manager could not resolve dependencies. Unreachable: " +
                    string.Join(", ", unavailableHosts.Take(3)) + ". " + packageError;
            return packageError ?? buildError;
        }

        private static string ShortDiagnostic(string line)
        {
            string safe = Regex.Replace(line, @"(https?://)[^\s/`'""@]+@", "$1[redacted]@", RegexOptions.IgnoreCase);
            return safe.Length <= 320 ? safe : safe.Substring(0, 320) + "…";
        }

        private static string ReadSetting(string text, string name)
        {
            var match = Regex.Match(text, @"^\s*" + Regex.Escape(name) + @":[ \t]*([^\r\n]*)", RegexOptions.Multiline);
            return match.Groups[1].Value.Trim().Trim('"', '\'');
        }

        private static bool IsInside(string path, string parent)
        {
            string prefix = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string absolute = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return absolute.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
                absolute.StartsWith(prefix + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        private static AndroidQueueProgress Update(int index, string state, string detail, string log = null, AndroidArtifactReport report = null)
        {
            return new AndroidQueueProgress { Index = index, State = state, Detail = detail, Log = log, Report = report };
        }

        private static string SafeName(string value)
        {
            string name = Regex.Replace(value, "[^A-Za-z0-9._-]+", "-");
            return name.Length <= 45 ? name : name.Substring(0, 45);
        }

        public static string FormatSize(long bytes) => (bytes / (1024d * 1024d)).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";

        private static string Git(string project, params string[] args) => RunProcess("git", project, args);

        internal static string RunProcess(string executable, string directory, IEnumerable<string> arguments,
            Dictionary<string, string> environment = null, Action pollProgress = null)
        {
            var start = new ProcessStartInfo(executable, string.Join(" ", arguments.Select(QuoteArgument)))
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            if (environment != null)
            {
                foreach (var pair in environment)
                {
                    if (pair.Value == null)
                        start.EnvironmentVariables.Remove(pair.Key);
                    else
                        start.EnvironmentVariables[pair.Key] = pair.Value;
                }
            }

            using (var process = Process.Start(start))
            {
                if (environment != null)
                    foreach (string key in environment.Keys)
                        start.EnvironmentVariables.Remove(key);
                if (process == null)
                    throw new InvalidOperationException("Could not start " + Path.GetFileName(executable) + ".");

                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (pollProgress != null)
                {
                    while (!process.WaitForExit(750))
                        pollProgress();
                    pollProgress();
                }
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    string description = stderr.Result.Trim();
                    if (description.Length > 800)
                        description = description.Substring(0, 800);
                    throw new InvalidOperationException(Path.GetFileName(executable) + " exited with code " +
                        process.ExitCode + "." + (string.IsNullOrEmpty(description) ? "" : " " + description));
                }
                return stdout.Result;
            }
        }

        private static string QuoteArgument(string value)
        {
            return "\"" + Regex.Replace(value, @"(\\*)(""|\z)", match =>
                new string('\\', match.Groups[1].Length * 2 + (match.Groups[2].Length == 0 ? 0 : 1)) + match.Groups[2].Value) + "\"";
        }

        private static string Redact(string text, params string[] secrets)
        {
            foreach (string secret in secrets.Where(secret => !string.IsNullOrEmpty(secret)).OrderByDescending(secret => secret.Length))
                text = text.Replace(secret, "[redacted]");
            return text;
        }
    }
}
