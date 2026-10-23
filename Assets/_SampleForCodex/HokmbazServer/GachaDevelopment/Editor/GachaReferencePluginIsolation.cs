using System;
using UnityEditor;

// Reference server executables remain usable on disk; their DLLs must not join the Unity client assemblies.
internal sealed class GachaReferencePluginIsolation : AssetPostprocessor
{
    private void OnPreprocessAsset()
    {
        if (!assetPath.StartsWith("Assets/_SampleForCodex/", StringComparison.OrdinalIgnoreCase)) return;
        var plugin = assetImporter as PluginImporter;
        if (plugin == null) return;
        plugin.SetCompatibleWithAnyPlatform(false);
        plugin.SetCompatibleWithEditor(false);
    }
}
