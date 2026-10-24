using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class AndroidDiagnosticsBuildMenu
{
    private const string Symbol = "HOKMBAZ_DIAGNOSTICS";
    private const string EnablePath = "Tools/Hokmbaz/Android Diagnostics/Enable TXT logs and button";
    private const string DisablePath = "Tools/Hokmbaz/Android Diagnostics/Disable for release";

    [MenuItem(EnablePath)]
    private static void Enable() { SetEnabled(true); }

    [MenuItem(DisablePath)]
    private static void Disable() { SetEnabled(false); }

    [MenuItem(EnablePath, true)]
    private static bool ValidateEnable() { Menu.SetChecked(EnablePath, IsEnabled()); return true; }

    [MenuItem(DisablePath, true)]
    private static bool ValidateDisable() { Menu.SetChecked(DisablePath, !IsEnabled()); return true; }

    private static bool IsEnabled()
    {
        var symbols = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';');
        return Array.IndexOf(symbols, Symbol) >= 0;
    }

    private static void SetEnabled(bool enabled)
    {
        var symbols = new List<string>(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'));
        symbols.RemoveAll(value => string.IsNullOrWhiteSpace(value) || value == Symbol);
        if (enabled) symbols.Add(Symbol);
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, string.Join(";", symbols));
        Debug.Log("Android TXT diagnostics " + (enabled ? "ENABLED for the next build." : "DISABLED for the next build (no capture or Logs button)."));
    }
}
