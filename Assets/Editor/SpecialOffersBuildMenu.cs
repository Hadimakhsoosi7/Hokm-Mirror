using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

public static class SpecialOffersBuildMenu
{
    private const string Symbol = "HOKMBAZ_SPECIAL_OFFERS_V2";
    private const string LegacyPath = "Tools/Hokmbaz/Special Offers/Legacy entity (current release)";
    private const string CampaignPath = "Tools/Hokmbaz/Special Offers/V2 campaigns (new release)";
    [MenuItem(LegacyPath)] private static void Legacy() { SetMode(false); }
    [MenuItem(CampaignPath)] private static void Campaigns() { SetMode(true); }
    [MenuItem(LegacyPath, true)] private static bool CheckLegacy() { Menu.SetChecked(LegacyPath, !Enabled()); return true; }
    [MenuItem(CampaignPath, true)] private static bool CheckV2() { Menu.SetChecked(CampaignPath, Enabled()); return true; }
    private static bool Enabled() { return Array.IndexOf(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'), Symbol) >= 0; }
    private static void SetMode(bool enabled)
    {
        var symbols = new List<string>(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'));
        symbols.RemoveAll(s => string.IsNullOrWhiteSpace(s) || s == Symbol);
        if (enabled) symbols.Add(Symbol);
        PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, string.Join(";", symbols));
        Debug.Log("Special Offers: " + (enabled ? "Manager/SpecialOffersV2" : "Manager/SpecialOffer") + " selected for the next Android build.");
    }
}
