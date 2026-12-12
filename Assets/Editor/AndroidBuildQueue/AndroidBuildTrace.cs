using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Hokmbaz.EditorBuilds
{
    [Serializable]
    internal sealed class AndroidBuildStep
    {
        public string description = "";
        public long duration = 0;
    }

    [Serializable]
    internal sealed class AndroidBuildMetrics
    {
        public AndroidBuildStep[] steps = Array.Empty<AndroidBuildStep>();
        public long duration = 0;
    }

    internal sealed class AndroidBuildTrace : IDisposable
    {
        private readonly string path;
        private StreamReader reader;
        private string pending = "";
        private string stage;

        public AndroidBuildMetrics Metrics { get; private set; }
        public double GradleSeconds { get; private set; }
        public double TextureAssetPercent { get; private set; }
        public string TextureAssetSize { get; private set; }

        public AndroidBuildTrace(string path) => this.path = path;

        public void Poll(Action<string> onStage)
        {
            try
            {
                if (reader == null)
                {
                    if (!File.Exists(path))
                        return;
                    reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete));
                }

                string text = pending + reader.ReadToEnd();
                int start = 0;
                int end;
                string previous = stage;
                while ((end = text.IndexOf('\n', start)) >= 0)
                {
                    ReadLine(text.Substring(start, end - start).TrimEnd('\r'));
                    start = end + 1;
                }
                pending = text.Substring(start);
                if (stage != previous && stage != null)
                    onStage(stage);
            }
            catch (IOException)
            {
                // The Editor can hold the log open while it creates or flushes it.
            }
            catch (UnauthorizedAccessException)
            {
                // Reading progress is optional. The process exit code still governs the build.
            }
        }

        private void ReadLine(string line)
        {
            const string progress = "DisplayProgressbar:";
            const string telemetry = "##utp:";
            if (line.StartsWith(progress, StringComparison.Ordinal))
            {
                string label = line.Substring(progress.Length).Trim();
                if (label.Length > 0)
                    stage = label;
            }
            else if (line.StartsWith("[Package Manager] Resolving", StringComparison.Ordinal))
                stage = "Resolving Unity packages";
            else if (line.StartsWith("Start importing ", StringComparison.Ordinal) &&
                (stage == null || stage == "Resolving Unity packages"))
                stage = "Importing assets";
            else if (line.StartsWith("Compiling shader ", StringComparison.Ordinal))
                stage = "Compiling shaders";
            else if (line.StartsWith("> Task ", StringComparison.Ordinal))
                stage = "Gradle " + line.Substring(7).Trim();
            else if (line.StartsWith(telemetry, StringComparison.Ordinal) && line.Contains("\"PlayerBuildInfo\""))
            {
                try
                {
                    Metrics = JsonUtility.FromJson<AndroidBuildMetrics>(line.Substring(telemetry.Length));
                }
                catch (ArgumentException)
                {
                    // Telemetry can change between Unity versions.
                }
            }
            else if (line.StartsWith("Textures ", StringComparison.Ordinal))
            {
                var match = Regex.Match(line, @"^Textures\s+([0-9.]+\s+[kmgt]b)\s+([0-9.]+)%",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (match.Success && double.TryParse(match.Groups[2].Value, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double percentage))
                {
                    TextureAssetPercent = percentage;
                    TextureAssetSize = match.Groups[1].Value;
                }
            }
            else if (line.Contains("Building Gradle project\" took"))
            {
                var match = Regex.Match(line, @"\btook ([0-9.]+) ms");
                if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double milliseconds))
                    GradleSeconds = milliseconds / 1000;
            }
        }

        public static double PreviousDuration(string runs, string branchName, string commit)
        {
            if (!Directory.Exists(runs))
                return 0;
            string pattern = "*-" + branchName + "-" + commit.Substring(0, 8) + ".log";
            foreach (string folder in Directory.EnumerateDirectories(runs).OrderByDescending(name => name, StringComparer.Ordinal))
            {
                foreach (string log in Directory.EnumerateFiles(folder, pattern))
                {
                    if (!File.Exists(Path.ChangeExtension(log, ".result")))
                        continue;
                    double seconds = (File.GetLastWriteTimeUtc(log) - File.GetCreationTimeUtc(log)).TotalSeconds;
                    if (seconds > 0)
                        return seconds;
                }
            }
            return 0;
        }

        public void Dispose() => reader?.Dispose();
    }
}
