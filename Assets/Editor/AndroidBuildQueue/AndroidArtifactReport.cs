using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEngine;

namespace Hokmbaz.EditorBuilds
{
    [Serializable]
    internal sealed class AndroidPackageSize
    {
        public string category;
        public long bytes;
    }

    [Serializable]
    internal sealed class AndroidArtifactReport
    {
        public string branch;
        public string commit;
        public string artifact;
        public string applicationId;
        public string versionName;
        public string versionCode;
        public string minSdk;
        public string targetSdk;
        public string signerSha256;
        public string[] permissions;
        public string[] manifestModules;
        public string[] permissionsAdded = Array.Empty<string>();
        public string[] permissionsRemoved = Array.Empty<string>();
        public string comparedTo;
        public string log;
        public long bytes;
        public long previousBytes;
        public double buildSeconds;
        public double unityBuildSeconds;
        public double gradleSeconds;
        public AndroidBuildStep[] slowestUnitySteps;
        public AndroidPackageSize[] packageSizeByCategory;
        public double textureAssetPercent;
        public string textureAssetSize;
        public int unityWarnings;
        public bool inputHandlingWarning;

        internal static string AndroidTools(string editor) => Path.Combine(
            Path.GetDirectoryName(editor), "Data", "PlaybackEngines", "AndroidPlayer");

        internal static void Sign(string editor, string intermediate, string output, bool bundle,
            string keystore, string alias, string storePassword, string keyPassword)
        {
            const string storeSecret = "HOKM_QUEUE_STORE_PASSWORD";
            const string keySecret = "HOKM_QUEUE_KEY_PASSWORD";
            var secrets = new Dictionary<string, string> { [storeSecret] = storePassword, [keySecret] = keyPassword };
            string tools = AndroidTools(editor);
            string jdk = Path.Combine(tools, "OpenJDK", "bin");
            string work = Path.GetDirectoryName(output);

            if (bundle)
            {
                using (var zip = ZipFile.Open(intermediate, ZipArchiveMode.Update))
                {
                    foreach (var signature in zip.Entries.Where(entry => Regex.IsMatch(entry.FullName,
                                 @"\AMETA-INF/(?:MANIFEST\.MF|[^/]+\.(?:SF|RSA|DSA|EC)|SIG-[^/]+)\z",
                                 RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).ToArray())
                        signature.Delete();
                }
                AndroidBuildQueueRunner.RunProcess(Path.Combine(jdk, "jarsigner.exe"), work,
                    new[] { "-keystore", keystore, "-storepass:env", storeSecret, "-keypass:env", keySecret,
                        "-signedjar", output, intermediate, alias }, secrets);
            }
            else
            {
                string signer = FindSdkJar(Path.Combine(tools, "SDK"), "build-tools", "apksigner.jar");
                AndroidBuildQueueRunner.RunProcess(Path.Combine(jdk, "java.exe"), work,
                    new[] { "-jar", signer, "sign", "--ks", keystore, "--ks-key-alias", alias,
                        "--ks-pass", "env:" + storeSecret, "--key-pass", "env:" + keySecret,
                        "--v4-signing-enabled", "false", "--out", output, intermediate },
                    secrets);
            }
        }

        internal static AndroidArtifactReport Inspect(string editor, string output, string branch, string commit,
            bool bundle, double seconds, string warnings, string log)
        {
            string tools = AndroidTools(editor);
            string jdk = Path.Combine(tools, "OpenJDK", "bin");
            string java = Path.Combine(jdk, "java.exe");
            string work = Path.GetDirectoryName(output);
            var permissions = new SortedSet<string>(StringComparer.Ordinal);
            var modules = new[] { "base" };
            XElement manifest;
            string fingerprint;
            if (bundle)
            {
                string bundletool = Directory.GetFiles(Path.Combine(tools, "Tools"), "bundletool*.jar")
                    .OrderByDescending(path => path, StringComparer.Ordinal).FirstOrDefault();
                if (bundletool == null)
                    throw new InvalidOperationException("The Android module does not include bundletool.");

                using (var zip = ZipFile.OpenRead(output))
                    modules = zip.Entries.Select(entry => entry.FullName.Split('/'))
                        .Where(parts => parts.Length == 3 && parts[1] == "manifest" && parts[2] == "AndroidManifest.xml")
                        .Select(parts => parts[0]).Distinct().OrderBy(value => value, StringComparer.Ordinal).ToArray();

                manifest = ReadManifest("base");
                foreach (var module in modules.Where(value => value != "base"))
                    ReadManifest(module);

                string signature = AndroidBuildQueueRunner.RunProcess(Path.Combine(jdk, "jarsigner.exe"), work,
                    new[] { "-J-Duser.language=en", "-J-Duser.country=US", "-verify", output });
                if (!signature.Contains("jar verified."))
                    throw new InvalidOperationException("The App Bundle signature could not be verified.");

                string certificate = AndroidBuildQueueRunner.RunProcess(Path.Combine(jdk, "keytool.exe"), work,
                    new[] { "-J-Duser.language=en", "-J-Duser.country=US", "-printcert", "-jarfile", output });
                fingerprint = Regex.Match(certificate, @"(?im)^\s*SHA256:\s*([0-9a-f:]+)").Groups[1].Value;

                XElement ReadManifest(string module)
                {
                    string xml = AndroidBuildQueueRunner.RunProcess(java, work,
                        new[] { "-jar", bundletool, "dump", "manifest", "--bundle=" + output, "--module=" + module });
                    return ParseManifest(xml, permissions);
                }
            }
            else
            {
                string sdk = Path.Combine(tools, "SDK");
                string analyzer = FindSdkJar(sdk, "cmdline-tools", "apkanalyzer-classpath.jar");
                string xml = AndroidBuildQueueRunner.RunProcess(java, work,
                    new[] { "-Dcom.android.sdklib.toolsdir=" + Path.GetDirectoryName(Path.GetDirectoryName(analyzer)),
                        "-classpath", analyzer, "com.android.tools.apk.analyzer.ApkAnalyzerCli", "manifest", "print", output });
                manifest = ParseManifest(xml, permissions);

                string signer = FindSdkJar(sdk, "build-tools", "apksigner.jar");
                string certificate = AndroidBuildQueueRunner.RunProcess(java, work,
                    new[] { "-jar", signer, "verify", "--print-certs", output });
                fingerprint = Regex.Match(certificate, @"(?im)certificate SHA-256 digest:\s*([0-9a-f:]+)").Groups[1].Value;
            }
            if (fingerprint.Replace(":", "").Length != 64)
                throw new InvalidOperationException("The signing certificate fingerprint could not be read.");

            var sdkInfo = manifest.Element("uses-sdk");
            int.TryParse(warnings, NumberStyles.Integer, CultureInfo.InvariantCulture, out int unityWarnings);
            return new AndroidArtifactReport
            {
                artifact = Path.GetFileName(output),
                branch = branch,
                commit = commit,
                bytes = new FileInfo(output).Length,
                buildSeconds = seconds,
                packageSizeByCategory = PackageSize(output, bundle),
                applicationId = (string)manifest.Attribute("package"),
                versionName = Attribute(manifest, "versionName"),
                versionCode = Attribute(manifest, "versionCode"),
                minSdk = Attribute(sdkInfo, "minSdkVersion"),
                targetSdk = Attribute(sdkInfo, "targetSdkVersion"),
                signerSha256 = fingerprint.Replace(":", "").ToUpperInvariant(),
                permissions = permissions.ToArray(),
                manifestModules = modules,
                unityWarnings = unityWarnings,
                log = log
            };
        }

        internal void CompareWithPrevious(string destination)
        {
            foreach (string folder in Directory.EnumerateDirectories(destination, "Android-*")
                         .OrderByDescending(path => path, StringComparer.Ordinal))
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*.report.json"))
                {
                    AndroidArtifactReport baseline;
                    try
                    {
                        baseline = JsonUtility.FromJson<AndroidArtifactReport>(File.ReadAllText(file));
                    }
                    catch (ArgumentException)
                    {
                        continue;
                    }
                    if (baseline?.permissions == null || baseline.artifact == null || baseline.branch != branch ||
                        Path.GetExtension(baseline.artifact) != Path.GetExtension(artifact))
                        continue;

                    comparedTo = baseline.commit;
                    previousBytes = baseline.bytes;
                    permissionsAdded = permissions.Except(baseline.permissions).ToArray();
                    permissionsRemoved = baseline.permissions.Except(permissions).ToArray();
                    return;
                }
            }
        }

        private static AndroidPackageSize[] PackageSize(string file, bool bundle)
        {
            using (var zip = ZipFile.OpenRead(file))
            {
                return zip.Entries.Where(entry => entry.Name.Length > 0)
                    .GroupBy(entry => PackageCategory(entry.FullName, bundle))
                    .Select(group => new AndroidPackageSize
                    {
                        category = group.Key,
                        bytes = group.Sum(entry => entry.CompressedLength)
                    })
                    .OrderByDescending(group => group.bytes).ToArray();
            }
        }

        private static string PackageCategory(string path, bool bundle)
        {
            string[] parts = path.Split('/');
            string first = parts[bundle && parts.Length > 1 ? 1 : 0];
            switch (first)
            {
                case "assets": return "Packaged assets";
                case "lib": return "Native libraries";
                case "dex": return "Android code";
                case "res": return "Android resources";
                default:
                    return first.StartsWith("classes", StringComparison.Ordinal) && first.EndsWith(".dex", StringComparison.Ordinal)
                        ? "Android code" : "Other package entries";
            }
        }

        private static string FindSdkJar(string sdk, string folder, string name)
        {
            string root = Path.Combine(sdk, folder);
            if (Directory.Exists(root))
            {
                foreach (string version in Directory.EnumerateDirectories(root).OrderByDescending(path => path, StringComparer.Ordinal))
                {
                    string file = Path.Combine(version, "lib", name);
                    if (File.Exists(file))
                        return file;
                }
            }
            throw new InvalidOperationException("The bundled Android SDK is missing " + name + ".");
        }

        private static XElement ParseManifest(string xml, ISet<string> permissions)
        {
            XElement manifest = XDocument.Parse(xml).Root;
            if (manifest == null || manifest.Name.LocalName != "manifest")
                throw new InvalidOperationException("The packaged Android manifest could not be read.");

            foreach (var element in manifest.Elements())
            {
                string name = element.Name.LocalName;
                if (name != "uses-permission" && !name.StartsWith("uses-permission-sdk-", StringComparison.Ordinal))
                    continue;

                string permission = Attribute(element, "name");
                if (!string.IsNullOrEmpty(permission))
                    permissions.Add(permission);
            }
            return manifest;
        }

        private static string Attribute(XElement element, string name) =>
            (string)element?.Attribute(XNamespace.Get("http://schemas.android.com/apk/res/android") + name);
    }
}
