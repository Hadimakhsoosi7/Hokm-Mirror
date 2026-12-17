#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;

internal sealed class AndroidResolverSettingsFix : IPostGenerateGradleAndroidProject
{
    public int callbackOrder => int.MaxValue;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        var settings = Path.Combine(path, "..", "settings.gradle");
        if (!File.Exists(settings)) return;

        var lines = File.ReadAllLines(settings);
        int start = System.Array.FindIndex(lines, line => line.Trim() == "// Android Resolver Repos Start");
        if (start < 1 || start + 1 >= lines.Length) return;

        // EDM can repeat the template's project path in the same repositories block.
        string declaration = lines[start + 1].Trim();
        if (!declaration.StartsWith("def unityProjectPath = ", System.StringComparison.Ordinal)) return;
        for (int i = start - 1; i >= 0; i--)
        {
            if (lines[i].Trim() == "repositories {") break;
            if (lines[i].Trim() != declaration) continue;

            lines[start + 1] = "";
            File.WriteAllLines(settings, lines);
            return;
        }
    }
}
#endif
