using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

/// <summary>Shared display helpers for gacha/palace UI.</summary>
public static class GachaText
{
    public static string ItemTitle(JToken token, string fallback = "آیتم")
    {
        if (token == null) return fallback;
        if (token.Type == JTokenType.String)
        {
            string value = (string)token;
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            if (!value.TrimStart().StartsWith("{")) return value;
            try { token = JObject.Parse(value); } catch { return fallback; }
        }
        return (string)token["Fa"] ?? (string)token["fa"] ?? (string)token["En"] ?? fallback;
    }

    public static string Rarity(string rarity)
    {
        return rarity == "Legendary" ? "افسانه‌ای" : rarity == "Epic" ? "حماسی" : rarity == "Rare" ? "کمیاب" : "معمولی";
    }

    /// <summary>Static localization components on artist labels would overwrite runtime data.</summary>
    public static void DetachLocalization(params TMP_Text[] labels)
    {
        foreach (var label in labels)
            if (label)
                foreach (var component in label.GetComponents<MonoBehaviour>())
                    if (component != label) component.enabled = false;
    }
}
